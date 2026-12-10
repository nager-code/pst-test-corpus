using OutlookPst.Inspection;
using OutlookPst.Ndb;

namespace PstTestCorpus.Cases;

/// <summary>Files as they should be: every reader reads them completely.</summary>
internal static class Sound
{
    private const string Written = "Written by the writer of OutlookPst.";

    private const string Rewritten =
        "Written by the writer of OutlookPst; its node database then written anew in another format or encoding, block " +
        "for block and node for node. The file has no allocation maps, and its header says so (fAMapValid 0): a reader " +
        "does not need them, and Outlook makes them anew.";

    public static IEnumerable<Case> All()
    {
        yield return new Case
        {
            Id = "sound/mixed",
            Title = "A little of everything",
            Details = "Unicode PST, blocks not encoded. Inbox with \"Invoice März\" (unread; To Erica, Cc Bob; categories; " +
                      "invoice.pdf of 100,000 bytes on an XBLOCK and an empty empty.txt) and \"Newsletter\" (HTML body); " +
                      "Inbox/Projects with \"Fwd: Original question\", which has \"Original question\" attached, which has " +
                      "notes.txt (\"inner\"); Archive and Old, both empty; Sent Items with \"Re: Plan 2027\"; Contacts with " +
                      "Erica Mustermann; Calendar with \"Review\" on 2026-03-14 from 09:15 to 10:15 UTC; and Deleted Items, empty, " +
                      "which every store has. All mails are from Alice <alice@example.com> and dated 2026-03-14 09:15 UTC.",
            Expected = "Reads completely: 6 messages in 8 folders below the top of the store, with the content above.",
            Open = Opens.Yes,
            Origin = Written,
            Spec = ["MS-PST"],
            Build = () => Stores.Mixed,
            Check = bytes =>
            {
                Checks.Verdict(bytes, PstReportVerdict.Consistent);
                Checks.Counts(bytes, folders: 8, messages: 6);
            },
        };
        foreach (var (name, format, encoding, title, words) in new[]
        {
            ("mixed-permute", PstFormat.Unicode, BlockEncoding.Permute, "sound/mixed, blocks encoded by permutation",
             "Unicode, blocks encoded by permutation (NDB_CRYPT_PERMUTE, \"compressible encryption\", what Outlook writes by default)"),
            ("mixed-cyclic", PstFormat.Unicode, BlockEncoding.Cyclic, "sound/mixed, blocks encoded cyclically",
             "Unicode, blocks encoded cyclically (NDB_CRYPT_CYCLIC, \"high encryption\"), keyed by the low 32 bits of each block ID"),
            ("mixed-ansi", PstFormat.Ansi, BlockEncoding.Permute, "sound/mixed in the ANSI format",
             "the ANSI format of Outlook 97 to 2002 (32-bit IDs and offsets), blocks encoded by permutation"),
            ("mixed-ansi-cyclic", PstFormat.Ansi, BlockEncoding.Cyclic, "sound/mixed in the ANSI format, blocks encoded cyclically",
             "the ANSI format, blocks encoded cyclically"),
        })
        {
            yield return new Case
            {
                Id = $"sound/{name}",
                Title = title,
                Details = $"The content of sound/mixed in {words}. The heaps, tables and properties inside the blocks are those of sound/mixed" +
                          (format == PstFormat.Ansi ? ", except that the row indexes of tables take 2-byte row indexes, as the ANSI format has them." : "."),
                Expected = "Reads completely, and exactly like sound/mixed.",
                Open = Opens.Yes,
                Origin = Rewritten,
                Spec = ["MS-PST 2.2.2.6", "MS-PST 5.1", "MS-PST 5.2"],
                Base = "sound/mixed",
                Build = () => Edit.Rewrite(Stores.Mixed, format, encoding),
                Check = bytes =>
                {
                    Checks.That(Checks.Report(bytes).Verdict != PstReportVerdict.Damaged, "The report finds damage.");
                    Checks.Counts(bytes, folders: 8, messages: 6);
                },
            };
        }
        yield return new Case
        {
            Id = "sound/large",
            Title = "Structures only many items bring",
            Details = "Unicode PST, blocks not encoded. Bulk holds 1,200 mails (\"Message 0000\" to \"Message 1199\", every third " +
                      "read), so the node and block B-trees have several levels and the contents table of Bulk keeps its rows " +
                      "in subnode blocks with a row index of several levels. Big holds \"Many attachments\", with 400 attachments " +
                      "part000.bin to part399.bin of 64 to 463 bytes (more subnodes than one SLBLOCK holds: an SIBLOCK above " +
                      "SLBLOCKs), and \"Many properties\", with 40 binary properties 0x6600 to 0x6627 of 3,000 bytes each " +
                      "(a heap of many blocks).",
            Expected = "Reads completely: 1,202 messages in 3 folders below the top of the store (with Deleted Items).",
            Open = Opens.Yes,
            Origin = Written,
            Spec = ["MS-PST 2.2.2.7", "MS-PST 2.2.2.8.3.3", "MS-PST 2.3.1", "MS-PST 2.3.4"],
            Build = () => Stores.Large,
            Check = bytes =>
            {
                Checks.Verdict(bytes, PstReportVerdict.Consistent);
                Checks.Counts(bytes, folders: 3, messages: 1202);
            },
        };
        yield return new Case
        {
            Id = "sound/huge-attachment",
            Title = "An attachment of 9 MB, on an XXBLOCK",
            Details = $"Unicode PST, blocks not encoded. Big holds \"Large attachment\" with large.bin of {Stores.HugeAttachmentLength:N0} " +
                      "bytes: more than one XBLOCK addresses, so the value is a list of lists of blocks (XXBLOCK). Its content " +
                      "is lines of 64 bytes, each starting with its offset in eight hex digits, which shows blocks read in " +
                      "the wrong order.",
            Expected = "Reads completely; the attachment, read out, is the lines as described.",
            Open = Opens.Yes,
            Origin = Written,
            Spec = ["MS-PST 2.2.2.8.3.2"],
            Build = () => Stores.HugeAttachment,
            Check = bytes => Checks.Verdict(bytes, PstReportVerdict.Consistent),
        };
    }
}
