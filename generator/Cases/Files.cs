using OutlookPst;
using OutlookPst.Inspection;

namespace PstTestCorpus.Cases;

/// <summary>Damage to the file as a whole: no PST, cut short, a wrong header checksum, bytes past its end.</summary>
internal static class Files
{
    private const string FromMixed = "sound/mixed, with the bytes changed as described.";

    public static IEnumerable<Case> All()
    {
        yield return new Case
        {
            Id = "damaged/file/not-a-pst",
            Title = "A file that is no PST",
            Details = "4,096 bytes that start with \"%PDF-1.7\" and a line break; the rest are zeros.",
            Expected = "Refused as no PST: the header does not start with \"!BDN\".",
            Open = Opens.No,
            Spec = ["MS-PST 2.2.2.6"],
            Origin = "Made by hand.",
            Build = () =>
            {
                var bytes = new byte[4096];
                "%PDF-1.7\n"u8.CopyTo(bytes);
                return bytes;
            },
        };
        yield return new Case
        {
            Id = "damaged/file/empty",
            Title = "An empty file",
            Details = "No bytes at all.",
            Expected = "Refused as no PST.",
            Open = Opens.No,
            Spec = ["MS-PST 2.2.2.6"],
            Origin = "Made by hand.",
            Build = () => Array.Empty<byte>(),
        };
        foreach (var (name, title, length, words, open) in new (string, string, Func<byte[], int>, string, Opens)[]
        {
            ("cut-in-header", "Cut short inside the header", _ => 563, "its first 563 bytes: one byte short of the header of a Unicode file", Opens.No),
            ("cut-after-header", "Cut short after the header", _ => 4096, "its first 4,096 bytes: the header, but none of the B-trees it points to", Opens.Either),
            ("cut-in-half", "Cut in half", b => b.Length / 2, "its first half", Opens.Either),
        })
        {
            yield return new Case
            {
                Id = $"damaged/file/{name}",
                Title = title,
                Details = $"sound/mixed, cut to {words}.",
                Expected = open == Opens.No
                    ? "Refused as damaged: the header is not all there."
                    : "Refused as damaged, or opened and found damaged where a B-tree page or block lies past the end. No " +
                      "read past the end is to be taken for data.",
                Open = open,
                Read = Reads.Damage,
                Spec = ["MS-PST 2.2.2.6"],
                Base = "sound/mixed",
                Origin = "sound/mixed, cut short.",
                Build = () => Stores.Mixed.AsSpan(0, length(Stores.Mixed)).ToArray(),
            };
        }
        yield return new Case
        {
            Id = "damaged/file/header-checksum",
            Title = "A header whose checksums do not fit",
            Details = "Byte 300 of the header has its lowest bit flipped. The byte is inside both CRCs of the header " +
                      "(dwCRCPartial, over bytes 8 to 478, and dwCRCFull, over bytes 8 to 523) and in rgbFM, the deprecated " +
                      "free map that readers ignore.",
            Expected = "Refused as damaged when checksums are checked. A reader that does not check them reads the file " +
                       "completely, like sound/mixed.",
            Open = Opens.No,
            Spec = ["MS-PST 2.2.2.6"],
            Base = "sound/mixed",
            Origin = FromMixed,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                bytes[300] ^= 0x01;
                return bytes;
            },
            Check = bytes => Checks.That(Edit.Read(bytes, pst => pst.Store.IpmSubtree!.GetFolders().Count, verifyChecksums: false) > 0,
                "Without checksums the file does not read."),
        };
        yield return new Case
        {
            Id = "damaged/file/bytes-appended",
            Title = "Bytes past the end the header gives",
            Details = "sound/mixed with 8,192 bytes of 0xCD appended: the file is longer than ibFileEof in its header says.",
            Expected = "Reads completely, like sound/mixed. A program that checks the file reports the bytes past the end; one " +
                       "that changes the file in place does not take them for free space it may write over without care, nor " +
                       "for blocks.",
            Open = Opens.Yes,
            Affects = ["read", "change", "report"],
            Spec = ["MS-PST 2.2.2.6"],
            Base = "sound/mixed",
            Origin = FromMixed,
            Build = () => Stores.Mixed.Concat(Enumerable.Repeat((byte)0xCD, 8192)).ToArray(),
            Check = bytes => Checks.Verdict(bytes, Checks.Report(bytes).Verdict, "file-trailing-data"),
        };
    }
}
