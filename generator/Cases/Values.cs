using System.Buffers.Binary;
using OutlookPst;
using OutlookPst.Foundation;
using OutlookPst.Ltp;
using OutlookPst.Messaging;
using OutlookPst.Ndb;

namespace PstTestCorpus.Cases;

/// <summary>Damage above the node database: folders in a ring, a message attached in itself, values no reader can take.</summary>
internal static class Values
{
    // MS-OXRTFCP 3.1.1, "Example 1: Simple Compressed RTF": {\rtf1\ansi\ansicpg1252\pard hello world}CRLF
    private static readonly byte[] SimpleRtf = Convert.FromHexString(
        "2d0000002b0000004c5a4675f1c5c7a703000a007263706731323542320af32068656c090020627705b06c647d0a800fa0");

    public static IEnumerable<Case> All()
    {
        yield return new Case
        {
            Id = "damaged/messaging/folders-in-a-ring",
            Title = "Folders that are each other's parents",
            Details = "Three folders A, B and C below the top of the store, B in A and C in B, with a mail in C. Then the " +
                      "hierarchy table of C is made to be that of A, so C lists B, which it is in; and the node of A gets C " +
                      "as its parent. Down the tree from the top, A holds B, which holds C, which holds B again; up the " +
                      "tree from any of the three, the parents go round.",
            Expected = "A walk down the tree ends: it does not go into a folder it came through, so it can read everything " +
                       "without meeting damage. A walk up the parents of a folder found by its NID is reported as damaged " +
                       "when it comes round. Recursion without either check overflows the stack.",
            Open = Opens.Yes,
            Read = Reads.Either,
            Hazards = ["loop", "recursion"],
            Affects = ["read", "copy", "export", "report"],
            Spec = ["MS-PST 2.4.4"],
            Origin = "Written by the writer of OutlookPst, then changed with its updater, which keeps the reference counts right.",
            Build = () =>
            {
                var bytes = Stores.Write(20, top => top.AddFolder("A").AddFolder("B").AddFolder("C").AddMessage(Stores.Mail("Mail in C", read: true)));
                return Edit.Change(bytes, file =>
                {
                    var pst = file.File;
                    var a = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "A");
                    var c = a.GetFolders().Single().GetFolders().Single();
                    if (!pst.Nodes.TryFindNode(new Nid(NidType.HierarchyTable, a.Nid.Index), out var tableOfA)) throw new InvalidOperationException();
                    if (!pst.Nodes.TryFindNode(a.Nid, out var nodeOfA)) throw new InvalidOperationException();
                    file.Updater.AddReference(tableOfA.DataBid);
                    file.Updater.AddReference(tableOfA.SubnodeBid);
                    file.Updater.AddNode(new Nid(NidType.HierarchyTable, c.Nid.Index), tableOfA.DataBid, tableOfA.SubnodeBid, c.Nid);
                    file.Updater.KeepNode(nodeOfA, c.Nid);
                });
            },
            Check = bytes => Edit.Read(bytes, pst =>
            {
                // Down from the top, the walk ends after A, B and C; up from any of them by its NID, the ring is reported.
                var a = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "A");
                int Count(OutlookPst.Messaging.PstFolder folder) => 1 + folder.GetFolders().Sum(Count);
                Checks.That(Count(a) == 3, $"Down from A, {Count(a)} folders are found.");
                var b = a.GetFolders().Single();
                var c = b.GetFolders().Single();
                foreach (var folder in new[] { a, b, c })
                    Checks.Refuses(() => _ = pst.Store.GetFolder(folder.Nid).Parent, "ring");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/messaging/folder-lists-itself",
            Title = "A folder whose hierarchy table lists the folder itself",
            Details = "Two folders A and B below the top of the store, with a mail in A. Then the hierarchy table of A is made " +
                      "to be that of the top of the store, so A lists A and B as its subfolders. The parents are right: A and " +
                      "B are in the top of the store, and up the tree nothing goes round.",
            Expected = "A walk down the tree ends: a folder is none of its own subfolders, so A is left out of the folders A " +
                       "lists, and B is found twice, in the top of the store and in A. Reads without damage, or with A reported " +
                       "as damaged. Recursion that follows every row without a check overflows the stack.",
            Open = Opens.Yes,
            Read = Reads.Either,
            Hazards = ["loop", "recursion"],
            Affects = ["read", "copy", "export", "report"],
            Spec = ["MS-PST 2.4.4", "MS-PST 2.4.4.4"],
            Origin = "Written by the writer of OutlookPst, then changed with its updater, which keeps the reference counts right.",
            Build = () =>
            {
                var bytes = Stores.Write(23, top =>
                {
                    top.AddFolder("A").AddMessage(Stores.Mail("Mail in A", read: true));
                    top.AddFolder("B");
                });
                Nid table = default;
                var changed = Edit.Change(bytes, file =>
                {
                    var pst = file.File;
                    var top = pst.Store.IpmSubtree!;
                    var a = top.GetFolders().Single(f => f.Name == "A");
                    if (!pst.Nodes.TryFindNode(new Nid(NidType.HierarchyTable, top.Nid.Index), out var tableOfTop)) throw new InvalidOperationException();
                    file.Updater.AddReference(tableOfTop.DataBid);
                    file.Updater.AddReference(tableOfTop.SubnodeBid);
                    table = new Nid(NidType.HierarchyTable, a.Nid.Index);
                    file.Updater.AddNode(table, tableOfTop.DataBid, tableOfTop.SubnodeBid, a.Nid);
                });
                return new Built(changed, $"node 0x{table.Value:X}, the hierarchy table of A.");
            },
            Check = bytes => Edit.Read(bytes, pst =>
            {
                // A does not list itself, and a walk down from the top ends.
                var top = pst.Store.IpmSubtree!;
                var a = top.GetFolders().Single(f => f.Name == "A");
                var inA = a.GetFolders();
                Checks.That(inA.All(f => f.Nid != a.Nid), "A is listed as a subfolder of itself.");
                Checks.That(inA.Any(f => f.Name == "B"), "A does not list B.");
                int found = 0;
                var pending = new Stack<PstFolder>([top]);
                while (pending.Count > 0 && found < 1000)
                {
                    found++;
                    foreach (var folder in pending.Pop().GetFolders()) pending.Push(folder);
                }
                Checks.That(found < 1000, "A walk down from the top of the store does not end.");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/messaging/message-attached-in-itself",
            Title = "A mail that is attached in itself",
            Details = "sound/mixed. \"Fwd: Original question\" has \"Original question\" attached. In the subnode list of the " +
                      "attachment, the entry of the attached message is made to name the data and the subnodes of " +
                      "\"Fwd: Original question\" itself; the block CRC is made to fit. So the attached message is the mail " +
                      "it is attached to, which has itself attached, without end. The reference counts of the blocks are " +
                      "as they were: one too low for the two blocks now named twice, one too high for the two named no more.",
            Expected = "Reported as damaged at a depth no mail reaches; above it the message reads. A program that opens " +
                       "attached messages recursively, to copy, export or index them, must stop.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["recursion", "amplification"],
            Affects = ["read", "copy", "export"],
            Spec = ["MS-PST 2.4.6.2", "MS-PST 2.2.2.8.3.3.1"],
            Base = "sound/mixed",
            Origin = "Made from sound/mixed by changing bytes in a subnode list, with the block CRC made to fit again.",
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var (list, at, outer) = Edit.Read(bytes, pst =>
                {
                    var outer = Ndb.MessageNode(pst, "Fwd: Original question");
                    var top = SlEntries(pst, outer.SubnodeBid).Single(e => e.Nid.Type == NidType.Attachment);
                    if (!pst.Nodes.TryFindBlock(top.SubnodeBid, out var list)) throw new InvalidOperationException("The attachment has no subnodes.");
                    var entries = SlEntries(pst, top.SubnodeBid);
                    int at = entries.FindIndex(e => e.Nid.Type is not (NidType.Attachment or NidType.RecipientTable or NidType.AttachmentTable));
                    if (at < 0 || entries.Count(e => e.Nid.Type is not (NidType.Attachment or NidType.RecipientTable or NidType.AttachmentTable)) != 1)
                        throw new InvalidOperationException("The attachment has not one attached message.");
                    return (list, at, outer);
                });
                var block = Edit.Block(bytes, list);
                BinaryPrimitives.WriteUInt64LittleEndian(block[(8 + at * 24 + 8)..], outer.DataBid.Value);
                BinaryPrimitives.WriteUInt64LittleEndian(block[(8 + at * 24 + 16)..], outer.SubnodeBid.Value);
                Edit.FixBlockCrc(bytes, list);
                return new Built(bytes, $"SLBLOCK 0x{list.Bid.Value:X} at offset {list.Offset}, entry {at + 1}.");
            },
        };

        yield return new Case
        {
            Id = "damaged/values/apptime-out-of-range",
            Title = "Application times no calendar holds",
            Details = "Three mails in the folder Times, each with a PtypFloatingTime (PT_APPTIME) property 0x6700 and a " +
                      "PtypMultipleFloatingTime property 0x6701 of two values, 45000.5 days (2023-03-15 12:00) and the bad one: " +
                      "\"Rounds past 9999\": 0x41469240FFFFFFFF, 2,958,465.9999999995 days, which rounds to 10000-01-01; " +
                      "\"After 9999\": 0x4146924100000000, 2,958,466 days; \"Not a number\": 0x7FF8000000000000, NaN.",
            Expected = "The values are reported as damaged when they are read as times; the rest of each mail reads. A " +
                       "reader that converts them without a check throws whatever its date type throws, or makes up a date.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Spec = ["MS-OXCDATA 2.11.1"],
            Origin = "Written by the writer of OutlookPst.",
            Build = () => Stores.Write(21, top =>
            {
                var folder = top.AddFolder("Times");
                foreach (var (subject, bits) in new[]
                {
                    ("Rounds past 9999", 0x41469240FFFFFFFFUL),
                    ("After 9999", 0x4146924100000000UL),
                    ("Not a number", 0x7FF8000000000000UL),
                })
                {
                    var value = BitConverter.GetBytes(bits);
                    var mail = Stores.Mail(subject, read: true);
                    mail.Properties.Add(new Property(0x6700, PropertyType.AppTime, value));
                    mail.Properties.Add(new Property(0x6701, PropertyType.MultipleAppTime, [.. BitConverter.GetBytes(45000.5), .. value]));
                    folder.AddMessage(mail);
                }
            }),
        };

        yield return new Case
        {
            Id = "damaged/values/compressed-rtf",
            Title = "RTF bodies that do not decompress",
            Details = "Five mails in the folder RTF, each with a PidTagRtfCompressed (0x1009) value made from example 1 of " +
                      "MS-OXRTFCP: \"Sound\" as it is (it decompresses to {\\rtf1\\ansi\\ansicpg1252\\pard hello world} and " +
                      "CR LF); \"Wrong CRC\" with one bit of the content flipped; \"Unknown type\" with the compression type " +
                      "LZFX, not LZFu or MELA; \"Claims 2 GB\" with a raw size (rawSize) of 0x7FFFFFF0 in its header; and " +
                      "\"No end mark\" cut 3 bytes short, with its sizes and CRC made to fit.",
            Expected = "The RTF of \"Sound\" reads; the others are reported as damaged when the RTF is read, and the rest of " +
                       "each mail reads. A reader that allocates the raw size first asks for 2 GB.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["memory"],
            Spec = ["MS-OXRTFCP 2.1.3"],
            Origin = "Written by the writer of OutlookPst.",
            Build = () => Stores.Write(22, top =>
            {
                var folder = top.AddFolder("RTF");
                var wrongCrc = (byte[])SimpleRtf.Clone();
                wrongCrc[20] ^= 0x01;
                var unknown = (byte[])SimpleRtf.Clone();
                "LZFX"u8.CopyTo(unknown.AsSpan(8));
                var huge = (byte[])SimpleRtf.Clone();
                BinaryPrimitives.WriteUInt32LittleEndian(huge.AsSpan(4), 0x7FFFFFF0);
                var cut = SimpleRtf.AsSpan(0, SimpleRtf.Length - 3).ToArray();
                BinaryPrimitives.WriteUInt32LittleEndian(cut, (uint)cut.Length - 4);
                BinaryPrimitives.WriteUInt32LittleEndian(cut.AsSpan(12), Crc.Compute(cut.AsSpan(16)));
                foreach (var (subject, rtf) in new[] { ("Sound", SimpleRtf), ("Wrong CRC", wrongCrc), ("Unknown type", unknown), ("Claims 2 GB", huge), ("No end mark", cut) })
                {
                    var mail = Stores.Mail(subject, read: true);
                    mail.Properties.Add(Property.Binary(0x1009, rtf));
                    folder.AddMessage(mail);
                }
            }),
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var messages = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "RTF").EnumerateMessages().ToDictionary(m => m.Subject!, m => m.Open());
                Checks.That(messages["Sound"].GetBodyRtf()!.Contains("hello world", StringComparison.Ordinal), "The sound RTF does not read.");
                foreach (var subject in new[] { "Wrong CRC", "Unknown type", "Claims 2 GB", "No end mark" })
                    Checks.Refuses(() => messages[subject].GetBodyRtf(), "");
                return 0;
            }),
        };
    }

    // The entries of an SLBLOCK: NID, data BID and subnode BID, 24 bytes each after a header of 8.
    private static List<(Nid Nid, Bid DataBid, Bid SubnodeBid)> SlEntries(PstFile pst, Bid bid)
    {
        var data = pst.Nodes.ReadBlock(bid);
        if (data[0] != 0x02 || data[1] != 0) throw new InvalidOperationException($"Block 0x{bid.Value:X} is no SLBLOCK.");
        int count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
        var entries = new List<(Nid, Bid, Bid)>();
        for (int i = 0; i < count; i++)
        {
            var entry = data.AsSpan(8 + i * 24);
            entries.Add((new Nid((uint)BinaryPrimitives.ReadUInt64LittleEndian(entry)), new Bid(BinaryPrimitives.ReadUInt64LittleEndian(entry[8..])),
                new Bid(BinaryPrimitives.ReadUInt64LittleEndian(entry[16..]))));
        }
        return entries;
    }
}
