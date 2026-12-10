using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PstTestCorpus;

/// <summary>A case with its file made.</summary>
internal sealed record Made(Case Case, byte[] Bytes, string? Where);

/// <summary>Writes <c>manifest.json</c>, which programs read, and <c>CASES.md</c>, which people read.</summary>
internal static class Manifest
{
    public static string Json(IReadOnlyList<Made> files)
    {
        var buffer = new MemoryStream();
        var options = new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var json = new Utf8JsonWriter(buffer, options))
        {
            json.WriteStartObject();
            json.WriteString("name", "pst-test-corpus");
            json.WriteString("description", "PST files, sound, hostile and damaged, with what a reader should do with each.");
            json.WriteString("license", "MIT");
            json.WriteString("homepage", "https://github.com/nager-code/pst-test-corpus");
            json.WriteNumber("version", 1);
            json.WriteStartArray("files");
            foreach (var made in files)
            {
                var c = made.Case;
                json.WriteStartObject();
                json.WriteString("path", c.File);
                json.WriteString("kind", c.Kind);
                json.WriteString("title", c.Title);
                json.WriteString("details", c.Details);
                if (made.Where != null) json.WriteString("where", made.Where);
                json.WriteString("expected", c.Expected);
                json.WriteString("open", Name(c.Open));
                json.WriteString("read", Name(c.Read));
                Strings(json, "hazards", c.Hazards);
                Strings(json, "affects", c.Affects);
                Strings(json, "spec", c.Spec);
                if (c.Base != null) json.WriteString("base", $"files/{c.Base}.pst");
                json.WriteString("origin", c.Origin);
                var (format, encoding) = Format(made.Bytes);
                if (format != null) json.WriteString("format", format); else json.WriteNull("format");
                if (encoding != null) json.WriteString("encoding", encoding); else json.WriteNull("encoding");
                json.WriteNumber("size", made.Bytes.Length);
                json.WriteString("sha256", Convert.ToHexStringLower(SHA256.HashData(made.Bytes)));
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray()).Replace("\r\n", "\n") + "\n";
    }

    public static string Markdown(IReadOnlyList<Made> files)
    {
        var md = new StringBuilder();
        md.Append("# The files\n\n");
        md.Append("Written by `generator/`; do not change this file by hand. `manifest.json` has the same for programs.\n\n");
        md.Append("**Open**: whether a careful reader opens the file. **Read**: what it meets reading everything the file holds: ");
        md.Append("`complete` (nothing to report), `damage` (damage it must report, and then go on with the rest or stop), ");
        md.Append("`either` (both are right). **Hazards**: what a program that follows the file without checks runs into.\n");
        foreach (var kind in new[] { "sound", "hostile", "damaged" })
        {
            md.Append(kind switch
            {
                "sound" => "\n## Sound\n\nFiles as they should be. Every reader reads them completely.\n",
                "hostile" => "\n## Hostile\n\nFiles the format allows, with content that trips programs that trust it.\n",
                _ => "\n## Damaged\n\nFiles that break the format, one damage each.\n",
            });
            md.Append("\n| File | What it is | Open | Read | Hazards |\n|---|---|---|---|---|\n");
            foreach (var made in files.Where(f => f.Case.Kind == kind))
            {
                var c = made.Case;
                md.Append($"| [`{c.Id[(kind.Length + 1)..]}`](#{Anchor(c.Id)}) | {Cell(c.Title)} | {Name(c.Open)} | {Name(c.Read)} | {string.Join(", ", c.Hazards)} |\n");
            }
            foreach (var made in files.Where(f => f.Case.Kind == kind))
            {
                var c = made.Case;
                md.Append($"\n### {c.Id}\n\n");
                md.Append($"[`{c.File}`]({c.File}), {made.Bytes.Length:N0} bytes");
                var (format, encoding) = Format(made.Bytes);
                if (format != null) md.Append($", {format}, block encoding {encoding}");
                md.Append(".\n\n");
                md.Append(Text(c.Details)).Append("\n\n");
                if (made.Where != null) md.Append("Where: ").Append(Text(made.Where)).Append("\n\n");
                md.Append("Expected: ").Append(Text(c.Expected)).Append("\n\n");
                md.Append($"Open: {Name(c.Open)}. Read: {Name(c.Read)}.");
                if (c.Hazards.Length > 0) md.Append($" Hazards: {string.Join(", ", c.Hazards)}.");
                md.Append($" For: {string.Join(", ", c.Affects)}.");
                if (c.Spec.Length > 0) md.Append($" Specification: {string.Join(", ", c.Spec)}.");
                md.Append('\n');
                if (c.Base != null) md.Append($"\nMade from [`files/{c.Base}.pst`](#{Anchor(c.Base)}).\n");
            }
        }
        return md.ToString();
    }

    /// <summary>The format and block encoding the header of the file states, or nulls when it is not readable.</summary>
    public static (string? Format, string? Encoding) Format(byte[] bytes)
    {
        if (bytes.Length < 564 || !bytes.AsSpan(0, 4).SequenceEqual("!BDN"u8)) return (null, null);
        int version = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(10));
        bool ost = bytes[8] == (byte)'S' && bytes[9] == (byte)'O';
        (string? format, int crypt) = version switch
        {
            14 or 15 => ("ansi", 461),
            >= 23 and < 36 => (ost ? "unicode-ost" : "unicode", 513),
            36 => ("unicode-4k", 513),
            _ => ((string?)null, 0),
        };
        if (format == null) return (null, null);
        string encoding = bytes[crypt] switch { 0x00 => "none", 0x01 => "permute", 0x02 => "cyclic", var b => $"0x{b:X2}" };
        return (format, encoding);
    }

    public static string Name(Opens open) => open switch { Opens.Yes => "yes", Opens.No => "no", _ => "either" };

    public static string Name(Reads read) => read switch { Reads.Complete => "complete", Reads.Damage => "damage", _ => "either" };

    private static void Strings(Utf8JsonWriter json, string name, string[] values)
    {
        json.WriteStartArray(name);
        foreach (var value in values) json.WriteStringValue(value);
        json.WriteEndArray();
    }

    // GitHub makes the anchor of a heading from its text: lower case, without what is neither letter, digit, space nor hyphen.
    private static string Anchor(string heading) =>
        new string(heading.ToLowerInvariant().Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or ' ' or '_').ToArray()).Replace(' ', '-');

    private static string Cell(string text) => Text(text).Replace("|", "\\|");

    // Text as Markdown shows it: a backslash escapes what follows it, and a < starts a tag or a link.
    private static string Text(string text) => text.Replace("\\", "\\\\").Replace("<", "&lt;");
}
