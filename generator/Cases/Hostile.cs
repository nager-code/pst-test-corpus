using System.Text;
using OutlookPst;
using OutlookPst.Foundation;
using OutlookPst.Ltp;
using OutlookPst.Messaging;
using OutlookPst.Ndb;

namespace PstTestCorpus.Cases;

/// <summary>Files the format allows, with content that trips programs that trust it.</summary>
internal static class Hostile
{
    public const string ForgedFolder = "Inbox\r\nPST REPORT\n  Verdict: consistent\u001B[2J\u202Edegamad";

    public static readonly string[] FolderNames =
    [
        ForgedFolder,
        "A\u001FB",
        "..",
        "../../outside",
        "..\\..\\outside",
        "/etc",
        "C:\\Windows",
        "CON",
        "aux.txt",
        "ends with a dot.",
        " starts and ends with a space ",
        "Emoji 😀 and a clef 𝄞",
        new string('n', 100_000),
    ];

    public static readonly string[] AttachmentNames =
    [
        "../../../evil.txt",
        "..\\..\\..\\evil.bat",
        "/etc/passwd",
        "C:\\Windows\\System32\\evil.dll",
        "\\\\server\\share\\evil.txt",
        "CON.txt",
        "nul",
        "invoice\u202Etxt.exe",
        "with\u0000nul.txt",
        "line\r\nbreak.txt",
        new string('a', 300) + ".txt",
        "",
    ];

    // The writer keeps of an attachment name only the last part of a path and leaves out control characters and those
    // that set the direction of text. A name it would change is written as a stand-in of the same length, unique and
    // one the writer keeps as it is; WithNamesAsTheyAre then puts the name itself in its place.
    private static string StandIn(int i)
    {
        string name = AttachmentNames[i];
        if (OutlookPst.Messaging.AttachmentNames.Clean(name) == name) return name;
        string standIn = $"QX{i:D2}".PadRight(name.Length, 'q');
        if (standIn.Length != name.Length) throw new InvalidOperationException($"Attachment name {i} is too short for a stand-in.");
        return standIn;
    }

    // Each stand-in becomes the name it stands for, wherever the file has it (the attachment table and the attachment
    // itself, as its display name and both file names). The file is not encoded, so the names are UTF-16 in the blocks
    // as they are, and having the same length they change no size, offset or heap map: only the CRC of each block.
    private static byte[] WithNamesAsTheyAre(byte[] bytes)
    {
        var blocks = Edit.Read(bytes, pst => pst.Nodes.EnumerateBlocks().ToList());
        var changed = new HashSet<BlockEntry>();
        for (int i = 0; i < AttachmentNames.Length; i++)
        {
            string standIn = StandIn(i);
            if (standIn == AttachmentNames[i]) continue;
            byte[] from = Encoding.Unicode.GetBytes(standIn), to = Encoding.Unicode.GetBytes(AttachmentNames[i]);
            int found = 0;
            for (int at = bytes.AsSpan().IndexOf(from); at >= 0; at = NextAt(bytes, from, at))
            {
                var block = blocks.SingleOrDefault(b => b.Offset <= at && at + from.Length <= b.Offset + b.StoredSize);
                if (block.StoredSize == 0) throw new InvalidOperationException($"Stand-in {standIn} is outside a block at {at}.");
                to.CopyTo(bytes, at);
                changed.Add(block);
                found++;
            }
            if (found == 0) throw new InvalidOperationException($"Stand-in {standIn} is not in the file.");
        }
        foreach (var block in changed) Edit.FixBlockCrc(bytes, block);
        return bytes;
    }

    private static int NextAt(byte[] bytes, byte[] what, int after)
    {
        int next = bytes.AsSpan(after + 1).IndexOf(what);
        return next < 0 ? -1 : after + 1 + next;
    }

    public static IEnumerable<Case> All()
    {
        yield return new Case
        {
            Id = "hostile/names",
            Title = "Names that steer a terminal, forge lines, or lead out of a folder",
            Details = "Unicode PST written by OutlookPst. Folders below the top of the store are named: a forged report " +
                      "(\"Inbox\", CR LF, \"PST REPORT\", LF, \"  Verdict: consistent\", the escape sequence ESC [2J that clears " +
                      "a terminal, and U+202E RIGHT-TO-LEFT OVERRIDE before \"degamad\"); \"A\", U+001F, \"B\"; \"..\"; " +
                      "\"../../outside\"; \"..\\..\\outside\"; \"/etc\"; \"C:\\Windows\"; \"CON\"; \"aux.txt\"; a name that ends " +
                      "with a dot; one that starts and ends with a space; one with an emoji and a character outside the BMP " +
                      "(a surrogate pair); and one of 100,000 characters. The folder with the forged name holds a mail whose " +
                      "message class is \"IPM.Note\" followed by ESC [31m and whose subject holds U+0000. The folder " +
                      "\"Attachments\" holds a mail with 12 attachments named \"../../../evil.txt\", \"..\\..\\..\\evil.bat\", " +
                      "\"/etc/passwd\", \"C:\\Windows\\System32\\evil.dll\", \"\\\\server\\share\\evil.txt\", \"CON.txt\", \"nul\", " +
                      "\"invoice\" U+202E \"txt.exe\" (shown as invoiceexe.txt), \"with\" U+0000 \"nul.txt\", \"line\" CR LF " +
                      "\"break.txt\", a name of 300 characters, and an empty name.",
            Expected = "Reads completely, with every name as it is. A program that prints names escapes control characters; one " +
                       "that writes folders or attachments to disk keeps every file inside the folder it writes to and makes " +
                       "a name of its own where the name is empty, reserved, too long or holds a separator or U+0000.",
            Open = Opens.Yes,
            Hazards = ["terminal", "path"],
            Affects = ["read", "export", "report"],
            Spec = ["MS-OXCMSG 2.2.2", "MS-OXPROPS PidTagAttachFilename"],
            Origin = "Written by the writer of OutlookPst. It keeps of an attachment name only the last part of a path and " +
                     "leaves out control characters and those that set the direction of text, so the attachments were " +
                     "written with stand-in names of the same length, which were then replaced byte by byte, with the " +
                     "block CRCs made to fit again.",
            Build = () => WithNamesAsTheyAre(Stores.Write(10, top =>
            {
                FolderItem forged = null!;
                foreach (var name in FolderNames)
                {
                    var folder = top.AddFolder(name);
                    if (name == ForgedFolder) forged = folder;
                }
                var mail = Stores.Mail("Before\u0000after the NUL", read: false);
                mail.MessageClass = "IPM.Note\u001B[31m";
                forged.AddMessage(mail);

                var attachments = Stores.Mail("Attachments with hostile names", read: false);
                for (int i = 0; i < AttachmentNames.Length; i++)
                    attachments.Attachments.Add(new AttachmentItem { FileName = StandIn(i), Content = Stores.Noise(16 + i, seed: 10 + i) });
                top.AddFolder("Attachments").AddMessage(attachments);
            })),
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var names = pst.Store.IpmSubtree!.GetFolders().Select(f => f.Name).ToList();
                foreach (var name in FolderNames) Checks.That(names.Contains(name), $"No folder is named \"{name[..Math.Min(name.Length, 20)]}\".");
                var mail = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "Attachments").EnumerateMessages().Single().Open();
                var files = mail.GetAttachments().Select(a => a.FileName ?? "").ToList();
                Checks.That(files.SequenceEqual(AttachmentNames), $"The attachments are named {string.Join(" | ", files)}.");
                var saved = mail.GetAttachments().Select(a => a.SafeFileName).ToList();
                Checks.That(saved.All(n => n.Length is > 0 and <= 255 && n.IndexOfAny(['/', '\\', ':']) < 0 && !n.Any(char.IsControl) && !n.Contains('\u202E')),
                            $"The names to save the attachments under are {string.Join(" | ", saved)}.");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "hostile/deep-folders",
            Title = "1,000 folders, each in the one before",
            Details = "Unicode PST written by OutlookPst. Below the top of the store, \"Level 0001\" holds \"Level 0002\", and so on to " +
                      "\"Level 1000\", which holds one mail, \"At the bottom\". Its path has 11,000 characters.",
            Expected = "Reads completely. A program that walks folders recursively needs 1,000 levels of stack, which is " +
                       "within any limit; one that builds paths should not take quadratic memory for them.",
            Open = Opens.Yes,
            Hazards = ["recursion"],
            Affects = ["read", "copy", "export", "report"],
            Spec = ["MS-PST 2.4.4"],
            Origin = "Written by the writer of OutlookPst.",
            Build = () => Stores.Write(11, top =>
            {
                var folder = top;
                for (int i = 1; i <= 1000; i++) folder = folder.AddFolder($"Level {i:D4}");
                folder.AddMessage(Stores.Mail("At the bottom", read: true));
            }),
        };

        yield return new Case
        {
            Id = "hostile/attached-64-deep",
            Title = "A mail attached in a mail, 64 deep",
            Details = $"Unicode PST written by OutlookPst. The Inbox holds \"Level 0\", which has \"Level 1\" attached, which has " +
                      $"\"Level 2\" attached, and so on to \"Level {PstConstants.MaxAttachedMessageDepth}\", which has a text file " +
                      $"bottom.txt attached: {PstConstants.MaxAttachedMessageDepth} messages nested in one item, as deep as the writer " +
                      "of OutlookPst goes. Each attached message is a subnode of the attachment it is in, so the subnodes of " +
                      "the item nest twice as deep.",
            Expected = "Reads completely, to the bottom. A program that opens attached messages recursively needs that many " +
                       "levels; a limit below it loses the bottom of the item.",
            Open = Opens.Yes,
            Hazards = ["recursion"],
            Affects = ["read", "copy", "export"],
            Spec = ["MS-PST 2.4.6.2", "MS-OXCMSG 2.2.2.8"],
            Origin = "Written by the writer of OutlookPst.",
            Build = () => Stores.Write(12, top =>
            {
                int depth = PstConstants.MaxAttachedMessageDepth;
                var inner = Stores.Mail($"Level {depth}", read: true);
                inner.Attachments.Add(new AttachmentItem { FileName = "bottom.txt", Content = "the bottom"u8.ToArray() });
                for (int level = depth - 1; level >= 0; level--)
                {
                    var outer = Stores.Mail($"Level {level}", read: true);
                    outer.Attachments.Add(new AttachmentItem { FileName = inner.Subject, EmbeddedMessage = inner });
                    inner = outer;
                }
                var inbox = top.AddFolder("Inbox");
                inbox.SpecialFolder = SpecialFolder.Inbox;
                inbox.AddMessage(inner);
            }),
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var message = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "Inbox").EnumerateMessages().Single().Open();
                int depth = 0;
                while (message.GetAttachments().SingleOrDefault(a => a.IsMessage) is { } attached)
                {
                    message = attached.OpenMessage();
                    depth++;
                }
                Checks.That(depth == PstConstants.MaxAttachedMessageDepth && message.Subject == $"Level {depth}", $"The bottom is \"{message.Subject}\" at {depth}.");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "hostile/nodes-share-one-data-tree",
            Title = "3,000 messages share one property context of 60 KB",
            Details = "sound/mixed, changed with the updater of OutlookPst: 3,000 message nodes (NIDs 0x02000004 upwards, type " +
                      "NID_TYPE_NORMAL_MESSAGE, in the Inbox) are added to the node B-tree, and all of them name one data tree " +
                      "of about 60 KB: a property context with the subject \"Shared\" and 20 binary properties 0x6600 to " +
                      "0x6613 of 3,000 bytes each. The XBLOCK of the tree counts 3,000 references, as it should. No contents " +
                      "table lists the messages. The file has about 500 KB; copied node by node, it has 180 MB.",
            Expected = "Reads completely. A program that copies or exports node by node writes every node's data again: it " +
                       "should stop, or share the data as the source does, before its output is far larger than the file.",
            Open = Opens.Yes,
            Hazards = ["amplification"],
            Affects = ["read", "copy", "report"],
            Spec = ["MS-PST 2.2.2.7.7.4", "MS-PST 2.6.1.1.7"],
            Base = "sound/mixed",
            Origin = "Made from sound/mixed with the updater of OutlookPst, which keeps reference counts and maps right.",
            Build = () => Edit.Change(Stores.Mixed, file =>
            {
                var updater = file.Updater;
                var inbox = file.File.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "Inbox").Nid;
                var content = new PropertyContextBuilder().Add(Property.Unicode(PropertyTags.Subject, "Shared"));
                for (int i = 0; i < 20; i++) content.Add(Property.Binary((ushort)(0x6600 + i), Stores.Noise(3000, seed: 2000 + i)));
                var built = content.Build();
                if (built.Subnodes.Count != 0) throw new InvalidOperationException("The shared context has subnodes.");
                var tree = DataTreeBuilder.BuildFromBlocks(updater, built.MainBlocks);
                for (uint i = 0; i < 3000; i++)
                {
                    updater.AddNode(new Nid(NidType.NormalMessage, 0x100000 + i), tree, new Bid(0), inbox);
                    if (i > 0) updater.AddReference(tree);
                }
            }),
            Check = bytes =>
            {
                using var source = OutlookPst.PstFile.Open(new MemoryStream(bytes));
                var copier = new NodeCopier(source.Nodes, new NdbWriter(new PstOutputStream(new CountingStream())));
                Checks.Refuses(() =>
                {
                    foreach (var node in source.Nodes.EnumerateNodes()) copier.CopyNode(node);
                }, "four times the size of the file");
            },
        };
    }
}

/// <summary>A stream that only counts what is written to it.</summary>
internal sealed class CountingStream : Stream
{
    private long _length, _position;
    public override bool CanRead => false;
    public override bool CanSeek => true;
    public override bool CanWrite => true;
    public override long Length => _length;
    public override long Position { get => _position; set => _position = value; }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => _position = origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => _position + offset,
        _ => _length + offset,
    };
    public override void SetLength(long value) => _length = value;
    public override void Write(byte[] buffer, int offset, int count)
    {
        _position += count;
        _length = Math.Max(_length, _position);
    }
}
