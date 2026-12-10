using System.Buffers.Binary;
using OutlookPst;
using OutlookPst.Foundation;
using OutlookPst.Messaging;
using OutlookPst.Ndb;

namespace PstTestCorpus.Cases;

/// <summary>Damage to the node database: pages, blocks, lists of blocks and subnodes, maps and reference counts.</summary>
internal static class Ndb
{
    private const string ByHand = "Made from its base by changing bytes, with the checksums made to fit again.";
    private const string ByUpdater =
        "Made from its base with the updater of OutlookPst, which writes the new blocks and nodes and keeps the reference " +
        "counts and maps right, so that the damage described is the only one.";

    public static IEnumerable<Case> All()
    {
        yield return new Case
        {
            Id = "damaged/ndb/block-checksum",
            Title = "A data block whose CRC does not fit",
            Details = "sound/mixed with one bit flipped in the first data block of more than 100 bytes the block B-tree " +
                      "lists, 50 bytes into the block; the CRC in the block trailer is as it was.",
            Expected = "The block is reported as damaged when it is read with checksums checked; everything else reads. A " +
                       "reader that does not check them reads the block with the bit flipped.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Spec = ["MS-PST 2.2.2.8.1", "MS-PST 5.3"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var block = Edit.Read(bytes, pst => pst.Nodes.EnumerateBlocks().First(b => !b.Bid.IsInternal && b.Size > 100));
                bytes[block.Offset + 50] ^= 0x40;
                return new Built(bytes, $"block 0x{block.Bid.Value:X} at offset {block.Offset}, byte {block.Offset + 50}.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/nbt-page-points-to-itself",
            Title = "A node B-tree page that lists itself as its child",
            Details = "sound/large, whose node B-tree has more than one level. The second entry of the root page of the " +
                      "node B-tree points to the root page itself (its BREF gets the BID and offset of the root); the page " +
                      "CRC is made to fit.",
            Expected = "Reported as damaged when the node B-tree is walked or searched: a page below the root cannot be the " +
                       "root, and its level (cLevel) does not go down. A walk that follows the pointer without a check " +
                       "goes round without end.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["loop", "recursion"],
            Spec = ["MS-PST 2.2.2.7.7"],
            Base = "sound/large",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Large.Clone();
                var root = Edit.Header(bytes).BrefNbt;
                if (bytes[root.Ib + Edit.PageLevel] == 0) throw new InvalidOperationException("The node B-tree has one level.");
                var entry = bytes.AsSpan((int)root.Ib + 24);
                BinaryPrimitives.WriteUInt64LittleEndian(entry[8..], root.Bid.Value);
                BinaryPrimitives.WriteUInt64LittleEndian(entry[16..], root.Ib);
                Edit.FixPageCrc(bytes, (long)root.Ib);
                return new Built(bytes, $"the root page of the node B-tree at offset {root.Ib}, entry 2 (bytes {root.Ib + 24} to {root.Ib + 47}).");
            },
            Check = bytes => Edit.Read(bytes, pst =>
            {
                Checks.Refuses(() => pst.Nodes.EnumerateNodes().Count(), "");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/ndb/nbt-page-reached-twice",
            Title = "A node B-tree page that two entries of its parent point to",
            Details = "sound/large. The last entry of the root page of the node B-tree points to the page the first entry " +
                      "points to; the page CRC is made to fit. The levels go down as they should, but one page is reached " +
                      "twice and the pages the last entry pointed to are not reached at all.",
            Expected = "Reported as damaged when the node B-tree is walked: the keys of a page are not above those of the " +
                       "page before, and the page is reached twice. A walk without that check lists the nodes of the page " +
                       "twice, and misses others.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["amplification"],
            Spec = ["MS-PST 2.2.2.7.7"],
            Base = "sound/large",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Large.Clone();
                var root = Edit.Header(bytes).BrefNbt;
                int count = bytes[root.Ib + Edit.PageEntryCount];
                if (count < 2) throw new InvalidOperationException("The root of the node B-tree has one entry.");
                bytes.AsSpan((int)root.Ib + 8, 16).CopyTo(bytes.AsSpan((int)root.Ib + (count - 1) * 24 + 8));
                Edit.FixPageCrc(bytes, (long)root.Ib);
                return new Built(bytes, $"the root page of the node B-tree at offset {root.Ib}, entry {count} of {count}.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/bbt-page-with-other-id",
            Title = "A block B-tree page whose trailer gives another ID than the reference to it",
            Details = "sound/large. The BID in the trailer of the root page of the block B-tree is 4 more than the BID the " +
                      "header gives for the page; the signature (wSig) is made to fit the new BID, and the CRC, which does " +
                      "not cover the BID, is as it was.",
            Expected = "Reported as damaged when the block B-tree is read: the page is not the page it is said to be.",
            Open = Opens.Either,
            Read = Reads.Damage,
            Spec = ["MS-PST 2.2.2.7.1"],
            Base = "sound/large",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Large.Clone();
                var root = Edit.Header(bytes).BrefBbt;
                ulong other = root.Bid.Value + 4;
                BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan((int)root.Ib + 504), other);
                if (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan((int)root.Ib + 498)) == Signature.Compute(root.Ib, root.Bid.Value))
                    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan((int)root.Ib + 498), Signature.Compute(root.Ib, other));
                return new Built(bytes, $"the root page of the block B-tree at offset {root.Ib}: BID 0x{root.Bid.Value:X} in the header, 0x{other:X} in the page.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/block-beyond-any-file",
            Title = "A block whose offset lies beyond any file",
            Details = "sound/mixed. The last entry of the first leaf page of the block B-tree gets the offset " +
                      "0x7FFFFFFFFFFFFFC0, which with the size of the block added is no number any more; the page CRC is made " +
                      "to fit. The header says the allocation maps are not valid (fAMapValid 0), so a program that changes " +
                      "the file makes them anew from the B-trees and meets the block, and the header checksums are made to fit.",
            Expected = "The block is reported as damaged when it is read; a program that changes the file in place and makes " +
                       "the maps anew refuses to, before it writes anything. Offsets plus sizes must not overflow.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["overwrite"],
            Affects = ["read", "change"],
            Spec = ["MS-PST 2.2.2.7.7.3", "MS-PST 2.6.1.1.4"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                long page = (long)Edit.Header(bytes).BrefBbt.Ib;
                while (bytes[page + Edit.PageLevel] != 0)
                    page = (long)BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan((int)page + 16));
                int entry = (int)page + (bytes[page + Edit.PageEntryCount] - 1) * 24;
                ulong bid = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(entry));
                BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(entry + 8), 0x7FFFFFFFFFFFFFC0);
                Edit.FixPageCrc(bytes, page);
                bytes[248] = 0; // fAMapValid
                Edit.FixHeaderChecksums(bytes);
                return new Built(bytes, $"block 0x{bid:X}, in the leaf page of the block B-tree at offset {page}.");
            },
            Check = bytes => Checks.Refuses(() => Update(bytes, _ => { }), ""),
        };

        yield return new Case
        {
            Id = "damaged/ndb/allocation-map-calls-used-space-free",
            Title = "An allocation map that calls the space in use free",
            Details = "sound/mixed. The first allocation map page (AMap, at offset 0x4400) marks only its own page and the " +
                      "PMap page after it as used; every other unit of its region, where the B-trees and blocks of the " +
                      "file are, is marked free. Its CRC is made to fit, and the header still says the maps are valid " +
                      "(fAMapValid 2).",
            Expected = "Reads completely: a reader does not need the maps. A program that changes the file in place and " +
                       "trusts the map writes its new blocks over blocks in use; it should check the map against the " +
                       "B-trees, or make the maps anew, before it takes space from it.",
            Open = Opens.Yes,
            Hazards = ["overwrite"],
            Affects = ["change", "report"],
            Spec = ["MS-PST 2.2.2.7.2", "MS-PST 2.6.1.1"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                const int amap = (int)PstConstants.FirstAMapOffset;
                if (bytes[248] != 0x02 || bytes[amap + 496] != (byte)PageType.AMap) throw new InvalidOperationException("The first map is not where it should be.");
                bytes.AsSpan(amap + 2, 494).Clear();
                Edit.FixPageCrc(bytes, amap);
                return bytes;
            },
            Check = bytes =>
            {
                // A change that adds mail keeps every mail the file had.
                var changed = Update(bytes, session =>
                {
                    for (int i = 0; i < 30; i++)
                    {
                        var mail = Stores.Mail($"Added {i:D2}", read: false);
                        mail.Body = new string((char)('a' + i % 26), 3000);
                        session.AddMessage("Inbox", mail);
                    }
                });
                var probe = Probe.Run(changed, TimeSpan.FromMinutes(1));
                Checks.That(probe.Opened && probe.Damaged == 0 && probe.Unexpected == null, $"After a change, the file reads with damage: {probe.FirstDamage}");
                Checks.That(Subjects(changed, "Inbox").Count == 32, "After a change, the Inbox does not hold 32 mails.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/block-on-allocation-map-page",
            Title = "A block that claims to lie on an allocation map page",
            Details = "sound/mixed. In the block B-tree, the entry of the data block of \"Newsletter\" (its property context) " +
                      "points at offset 0x4400, where the first allocation map page (AMap) is; the page CRC is made to fit. " +
                      "The maps are as they were, and the header still says they are valid (fAMapValid 2).",
            Expected = "Reported as damaged when the message is read: the bytes there are a map page, not the block. A program " +
                       "that changes the file in place refuses the change before it writes anything. It writes the map page " +
                       "of a region anew when it takes or gives up space there, so taking the block at its word would have " +
                       "the map written over the block, or the space of the map given up as the space of the block.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["overwrite"],
            Affects = ["read", "change"],
            Spec = ["MS-PST 2.2.2.7.2", "MS-PST 2.2.2.7.7.3", "MS-PST 2.6.1.1"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                const long amap = PstConstants.FirstAMapOffset;
                if (bytes[248] != 0x02 || bytes[amap + 496] != (byte)PageType.AMap) throw new InvalidOperationException("The first map is not where it should be.");
                var (bid, leaves) = Edit.Read(bytes, pst =>
                {
                    if (!pst.Nodes.TryFindBlock(MessageNode(pst, "Newsletter").DataBid, out var block)) throw new InvalidOperationException("No block for \"Newsletter\".");
                    return (block.Bid, pst.Nodes.EnumeratePages(pst.Header.BrefBbt, PageType.Bbt).Select(p => (int)p.Ib).Where(ib => bytes[ib + Edit.PageLevel] == 0).ToList());
                });
                foreach (int page in leaves)
                {
                    for (int i = 0; i < bytes[page + Edit.PageEntryCount]; i++)
                    {
                        int entry = page + i * 24;
                        if ((BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(entry)) & ~Bid.ReservedMask) != (bid.Value & ~Bid.ReservedMask)) continue;
                        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(entry + 8), (ulong)amap);
                        Edit.FixPageCrc(bytes, page);
                        return new Built(bytes, $"block 0x{bid.Value:X}, entry {i + 1} of the BBT leaf page at offset {page}.");
                    }
                }
                throw new InvalidOperationException($"Block 0x{bid.Value:X} is not in the block B-tree.");
            },
            Check = bytes =>
            {
                // A change that adds a mail to the Inbox is refused before it writes anything.
                Checks.Refuses(() => Update(bytes, session => session.AddMessage("Inbox", Stores.Mail("After", read: true))), "allocation map");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/reference-count-too-low",
            Title = "A block two nodes use, counted as used by one",
            Details = "sound/mixed, in which the folders Archive and Old are both empty, so their contents tables are the " +
                      "same, byte for byte. The node of the contents table of Old names the data block of the contents table " +
                      "of Archive, whose count of references (cRef) stays 2: referred to once, where two nodes refer to it. " +
                      "The block the table of Old had is given up.",
            Expected = "Reads completely. A program that changes the file in place and trusts the count gives the block up " +
                       "when one of the two folders goes or its table changes, and the table of the other folder is lost. It " +
                       "should count the references to the blocks it gives up (OutlookPst: PstUpdateOptions." +
                       "VerifyReferenceCounts), or at least not take the count of a damaged file at its word.",
            Open = Opens.Yes,
            Hazards = ["overwrite"],
            Affects = ["change", "report"],
            Spec = ["MS-PST 2.2.2.7.7.3", "MS-PST 2.6.1.1.7"],
            Base = "sound/mixed",
            Origin = "Made from sound/mixed with the updater of OutlookPst, which is told of no new reference to the shared block.",
            Build = () =>
            {
                Bid shared = default;
                var bytes = Edit.Change(Stores.Mixed, file =>
                {
                    var pst = file.File;
                    var archive = ContentsTable(pst, "Archive");
                    var old = ContentsTable(pst, "Old");
                    Checks.That(pst.Nodes.ReadData(archive.DataBid).ToArray().AsSpan().SequenceEqual(pst.Nodes.ReadData(old.DataBid).ToArray())
                                && archive.SubnodeBid.Value == 0 && old.SubnodeBid.Value == 0, "The contents tables of Archive and Old differ.");
                    shared = archive.DataBid;
                    file.Updater.AddNode(old.Nid, archive.DataBid, new Bid(0), old.ParentNid);
                });
                return new Built(bytes, $"block 0x{shared.Value:X}, named by the nodes of the contents tables of Archive and Old.");
            },
            Check = bytes =>
            {
                // Trusting the count, a change that deletes Old loses the table of Archive; counting, it keeps it.
                var old = Edit.Read(bytes, pst => Folder(pst, "Old").Nid);
                foreach (bool verify in new[] { false, true })
                {
                    var options = new PstUpdateOptions { VerifyReferenceCounts = verify };
                    options.LeaveOut.Add(old);
                    var changed = Update(bytes, _ => { }, options);
                    var probe = Probe.Run(changed, TimeSpan.FromMinutes(1));
                    Checks.That(verify ? probe.Damaged == 0 : probe.Damaged > 0,
                        verify ? $"Counting the references, the change still lost data: {probe.FirstDamage}" : "Trusting the count, the change lost nothing.");
                }
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/xblock-names-one-block-repeatedly",
            Title = "A list of blocks that names one block again and again",
            Details = "sound/mixed. The XBLOCK of invoice.pdf (100,000 bytes in 13 blocks) names its first block in every " +
                      "entry, and its total (lcbTotal) is what that adds up to; the block CRC is made to fit. So a few " +
                      "kilobytes of file claim a value made of one block repeated.",
            Expected = "Reported as damaged when the value is read: a list of blocks names no block twice, and the blocks " +
                       "it names must add up to its total. A reader that allocates the total first, or reads the block once " +
                       "for each entry, does work the file does not have the bytes for.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["amplification", "memory"],
            Affects = ["read", "copy", "change"],
            Spec = ["MS-PST 2.2.2.8.3.2.1"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var list = Edit.Read(bytes, pst => pst.Nodes.EnumerateBlocks().First(b => b.Bid.IsInternal && pst.Nodes.ReadBlock(b) is [0x01, 0x01, ..]));
                var block = Edit.Block(bytes, list);
                int count = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
                for (int i = 1; i < count; i++) block.Slice(8, 8).CopyTo(block[(8 + i * 8)..]);
                BinaryPrimitives.WriteUInt32LittleEndian(block[4..], (uint)(count * 8176));
                Edit.FixBlockCrc(bytes, list);
                return new Built(bytes, $"XBLOCK 0x{list.Bid.Value:X} at offset {list.Offset}, {count} entries.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/xxblock-total-too-large",
            Title = "A list of lists of blocks that claims 4 GB",
            Details = "sound/huge-attachment. The total (lcbTotal) of the XXBLOCK of large.bin is 0xFFFFFFFF; the block CRC " +
                      "is made to fit. The blocks it names hold 9 MB.",
            Expected = "Reported as damaged when the value is read: the blocks do not add up to the total. A reader that " +
                       "allocates the total first asks for 4 GB.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["memory"],
            Spec = ["MS-PST 2.2.2.8.3.2.2"],
            Base = "sound/huge-attachment",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.HugeAttachment.Clone();
                var list = Edit.Read(bytes, pst => pst.Nodes.EnumerateBlocks().Single(b => b.Bid.IsInternal && pst.Nodes.ReadBlock(b) is [0x01, 0x02, ..]));
                BinaryPrimitives.WriteUInt32LittleEndian(Edit.Block(bytes, list)[4..], uint.MaxValue);
                Edit.FixBlockCrc(bytes, list);
                return new Built(bytes, $"XXBLOCK 0x{list.Bid.Value:X} at offset {list.Offset}.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ndb/xxblock-names-one-list-repeatedly",
            Title = "A list of lists that names one list 1,021 times, which names one block 1,021 times",
            Details = "sound/mixed. The property context of \"Newsletter\" is replaced by an XXBLOCK that names one XBLOCK in " +
                      "all of its 1,021 entries, with a total of 0xFFFFFFFF; that XBLOCK names one block of 8 bytes in all " +
                      "of its 1,021 entries. Two blocks of 8 KB claim a million entries, and a value of 4 GB. The reference " +
                      "counts say how often each block is named.",
            Expected = "Reported as damaged when the message is opened, before the lists are read out: a list names no list " +
                       "or block twice. The contents table of the Inbox still lists the message.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["amplification", "memory"],
            Affects = ["read", "copy"],
            Spec = ["MS-PST 2.2.2.8.3.2"],
            Base = "sound/mixed",
            Origin = ByUpdater,
            Build = () => Edit.Change(Stores.Mixed, file =>
            {
                var updater = file.Updater;
                var message = MessageNode(file.File, "Newsletter");
                var data = updater.AddBlock([1, 2, 3, 4, 5, 6, 7, 8]);
                var list = updater.AddBlock(Edit.DataList(1, 0, Enumerable.Repeat(data, 1021)), isInternal: true);
                for (int i = 1; i < 1021; i++) updater.AddReference(data);
                var top = updater.AddBlock(Edit.DataList(2, uint.MaxValue, Enumerable.Repeat(list, 1021)), isInternal: true);
                for (int i = 1; i < 1021; i++) updater.AddReference(list);
                updater.AddReference(message.SubnodeBid);
                updater.AddNode(message.Nid, top, message.SubnodeBid, message.ParentNid);
            }),
        };

        yield return new Case
        {
            Id = "damaged/ndb/subnode-lists-fan-out",
            Title = "Subnode lists that name the list below them 340 times, four levels deep",
            Details = "sound/mixed. The subnodes of \"Re: Plan 2027\" are replaced by four levels of SLBLOCKs of 340 entries " +
                      "each (attachments 1 to 340); every entry names one data block of 3 bytes and, as its own subnodes, the " +
                      "list of the level below. From a few kilobytes, 340 to the third power, 39 million, paths lead to the last " +
                      "list, and 13 billion to its entries. The reference counts say how often each block is named.",
            Expected = "A reader that reads the message's own subnodes meets 340 attachments whose data is no property " +
                       "context, and reports them as damaged. A program that copies the message with its subnodes, subnode " +
                       "by subnode, must not follow the shared lists without end: it should copy each list once or refuse.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["amplification"],
            Affects = ["read", "copy"],
            Spec = ["MS-PST 2.2.2.8.3.3"],
            Base = "sound/mixed",
            Origin = ByUpdater,
            Build = () => Edit.Change(Stores.Mixed, file =>
            {
                var updater = file.Updater;
                var message = MessageNode(file.File, "Re: Plan 2027");
                var data = updater.AddBlock([1, 2, 3]);
                var below = new Bid(0);
                for (int level = 0; level < 4; level++)
                {
                    var entries = Enumerable.Range(0, SubnodeBlockBuilder.MaxSlEntries)
                        .Select(i => new SlEntry(new Nid(NidType.Attachment, (uint)(i + 1)), data, below)).ToList();
                    for (int i = level == 0 ? 1 : 0; i < entries.Count; i++) updater.AddReference(data);
                    if (below.Value != 0)
                        for (int i = 1; i < entries.Count; i++) updater.AddReference(below);
                    below = updater.AddBlock(SubnodeBlockBuilder.BuildSlBlock(entries), isInternal: true);
                }
                updater.AddReference(message.DataBid);
                updater.AddNode(message.Nid, message.DataBid, below, message.ParentNid);
            }),
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var node = MessageNode(pst, "Re: Plan 2027");
                var copier = new NodeCopier(pst.Nodes, new NdbWriter(new PstOutputStream(new CountingStream())));
                Checks.Refuses(() => copier.CopyNode(node), "more than once below one node");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/ndb/subnode-lists-1000-deep",
            Title = "Subnode lists nested 1,000 deep",
            Details = "sound/mixed. The subnodes of the contact \"Erica Mustermann\" are replaced by a chain of 1,000 SLBLOCKs: " +
                      "each has one entry (attachment 1) with a data block of 3 bytes and, as its subnodes, the next list. " +
                      "No message nests that deep: an attached message takes two levels, and the writer of OutlookPst goes " +
                      "to 64 attached messages.",
            Expected = "A reader that reads the contact's own subnodes meets an attachment whose data is no property context. " +
                       "A program that copies subnodes recursively must stop at a depth no message reaches, not at the end " +
                       "of its stack.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["recursion"],
            Affects = ["read", "copy"],
            Spec = ["MS-PST 2.2.2.8.3.3"],
            Base = "sound/mixed",
            Origin = ByUpdater,
            Build = () => Edit.Change(Stores.Mixed, file =>
            {
                var updater = file.Updater;
                var contact = MessageNode(file.File, "Erica Mustermann");
                var data = updater.AddBlock([1, 2, 3]);
                var below = new Bid(0);
                for (int level = 0; level < 1000; level++)
                {
                    if (level > 0) updater.AddReference(data);
                    below = updater.AddBlock(SubnodeBlockBuilder.BuildSlBlock([new SlEntry(new Nid(NidType.Attachment, 1), data, below)]), isInternal: true);
                }
                updater.AddReference(contact.DataBid);
                updater.AddNode(contact.Nid, contact.DataBid, below, contact.ParentNid);
            }),
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var copier = new NodeCopier(pst.Nodes, new NdbWriter(new PstOutputStream(new CountingStream())));
                Checks.Refuses(() => copier.CopyNode(MessageNode(pst, "Erica Mustermann")), "nest too deep");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/ndb/siblock-points-to-itself",
            Title = "A subnode index that lists itself",
            Details = "sound/large. \"Many attachments\" has more subnodes than one SLBLOCK holds, so its subnodes are an SIBLOCK " +
                      "over SLBLOCKs. The second entry of the SIBLOCK names the SIBLOCK itself; the block CRC is made to fit.",
            Expected = "Reported as damaged when the subnodes of the message are read: an SIBLOCK names SLBLOCKs, and no " +
                       "block twice. A reader that follows the entry without a check goes round without end.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["loop", "recursion"],
            Spec = ["MS-PST 2.2.2.8.3.3.2"],
            Base = "sound/large",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Large.Clone();
                var siblock = Edit.Read(bytes, pst =>
                    pst.Nodes.TryFindBlock(MessageNode(pst, "Many attachments").SubnodeBid, out var b) ? b : throw new InvalidOperationException("No subnodes."));
                var block = Edit.Block(bytes, siblock);
                if (block[0] != 0x02 || block[1] != 1) throw new InvalidOperationException("The subnodes are not an SIBLOCK.");
                BinaryPrimitives.WriteUInt64LittleEndian(block[(8 + 16 + 8)..], siblock.Bid.Value);
                Edit.FixBlockCrc(bytes, siblock);
                return new Built(bytes, $"SIBLOCK 0x{siblock.Bid.Value:X} at offset {siblock.Offset}, entry 2.");
            },
        };
    }

    /// <summary>The node of the one message with this subject, in any folder.</summary>
    public static NodeEntry MessageNode(PstFile pst, string subject)
    {
        foreach (var folder in AllFolders(pst))
            foreach (var message in folder.EnumerateMessages())
                if (message.Subject == subject)
                    return pst.Nodes.TryFindNode(message.Nid, out var node) ? node : throw new InvalidOperationException($"No node for \"{subject}\".");
        throw new InvalidOperationException($"No message \"{subject}\".");
    }

    public static PstFolder Folder(PstFile pst, string name) => AllFolders(pst).Single(f => f.Name == name);

    public static NodeEntry ContentsTable(PstFile pst, string folder) =>
        pst.Nodes.TryFindNode(new Nid(NidType.ContentsTable, Folder(pst, folder).Nid.Index), out var node) ? node : throw new InvalidOperationException($"No contents table for {folder}.");

    public static IEnumerable<PstFolder> AllFolders(PstFile pst)
    {
        var folders = new Stack<PstFolder>([pst.Store.IpmSubtree!]);
        while (folders.Count > 0)
        {
            var folder = folders.Pop();
            yield return folder;
            foreach (var child in folder.GetFolders()) folders.Push(child);
        }
    }

    public static List<string> Subjects(byte[] bytes, string folder) =>
        Edit.Read(bytes, pst => Folder(pst, folder).EnumerateMessages().Select(m => m.Subject ?? "").ToList());

    /// <summary>Changes a copy of the file with the public API of OutlookPst and returns the bytes it then has.</summary>
    public static byte[] Update(byte[] bytes, Action<PstExportSession> add, PstUpdateOptions? options = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"pst-test-corpus-{Guid.NewGuid():N}.pst");
        try
        {
            File.WriteAllBytes(path, bytes);
            using (var session = PstExportSession.Update(path, options))
            {
                add(session);
                session.Complete();
            }
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
