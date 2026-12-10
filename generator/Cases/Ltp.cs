using System.Buffers.Binary;
using OutlookPst;
using OutlookPst.Foundation;
using OutlookPst.Ltp;
using OutlookPst.Messaging;
using OutlookPst.Ndb;

namespace PstTestCorpus.Cases;

/// <summary>Damage to the lists, tables and contexts in the blocks: heaps, table contexts and the name-to-ID map.</summary>
internal static class Ltp
{
    private const string ByHand = "Made from its base by changing bytes in a block, with the block CRC made to fit again.";
    private const string ByUpdater =
        "Made from its base with the updater of OutlookPst, which writes the new blocks and nodes and keeps the reference " +
        "counts and maps right, so that the damage described is the only one.";

    public static IEnumerable<Case> All()
    {
        yield return new Case
        {
            Id = "damaged/ltp/heap-item-outside-block",
            Title = "A heap item that ends past the end of its block",
            Details = "sound/mixed. In the heap of the message store (NID 0x21), the page map gives the first item an end of " +
                      "0xFFF0, far past the end of the block.",
            Expected = "Reported as damaged when the properties of the store are read. A reader that takes the offsets of " +
                       "the page map without checking them against the block reads past it.",
            Open = Opens.Either,
            Read = Reads.Damage,
            Spec = ["MS-PST 2.3.1.5"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var block = Edit.Read(bytes, pst => pst.Nodes.TryFindBlock(pst.GetNode(Nid.MessageStore).DataBid, out var e) ? e : throw new InvalidOperationException());
                var heap = Edit.Block(bytes, block);
                int map = BinaryPrimitives.ReadUInt16LittleEndian(heap);
                BinaryPrimitives.WriteUInt16LittleEndian(heap[(map + 6)..], 0xFFF0);
                Edit.FixBlockCrc(bytes, block);
                return new Built(bytes, $"block 0x{block.Bid.Value:X} at offset {block.Offset}, the page map at {map} into it.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ltp/table-rows-too-short-for-their-id",
            Title = "A table whose rows are too short for their row ID",
            Details = "sound/mixed. The TCINFO of the hierarchy table of the top of the store says the table has no columns " +
                      "and rows of one byte. The layout adds up, but a row cannot hold the 4 bytes of its ID (dwRowID).",
            Expected = "Reported as damaged when the folders below the top of the store are listed.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Spec = ["MS-PST 2.3.4.1"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var block = HierarchyTableBlock(bytes);
                var heap = Edit.Block(bytes, block);
                var info = Edit.HeapItem(heap, BinaryPrimitives.ReadUInt32LittleEndian(heap[4..]));
                if (info[0] != TableContext.ClientSignature) throw new InvalidOperationException("No TCINFO.");
                info[1] = 0;
                info.Slice(2, 6).Clear();
                BinaryPrimitives.WriteUInt16LittleEndian(info[8..], 1);
                Edit.FixBlockCrc(bytes, block);
                return new Built(bytes, $"block 0x{block.Bid.Value:X} at offset {block.Offset}.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ltp/table-lists-a-folder-twice",
            Title = "A hierarchy table that lists one folder twice",
            Details = "sound/mixed. In the hierarchy table of the top of the store, the second row gets the row ID (the NID) " +
                      "of the first; the rest of the row is as it was. So one folder is listed twice, and the folder of " +
                      "the second row is listed nowhere.",
            Expected = "A reader lists the folder once, or reports the table as damaged. A walk that follows each row goes " +
                       "into the folder twice.",
            Open = Opens.Yes,
            Read = Reads.Either,
            Hazards = ["amplification"],
            Affects = ["read", "copy", "report"],
            Spec = ["MS-PST 2.3.4.4", "MS-PST 2.4.4.4"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var block = HierarchyTableBlock(bytes);
                var heap = Edit.Block(bytes, block);
                var info = Edit.HeapItem(heap, BinaryPrimitives.ReadUInt32LittleEndian(heap[4..]));
                int rowSize = BinaryPrimitives.ReadUInt16LittleEndian(info[8..]);
                var rows = Edit.HeapItem(heap, BinaryPrimitives.ReadUInt32LittleEndian(info[14..]));
                rows[..4].CopyTo(rows[rowSize..]);
                Edit.FixBlockCrc(bytes, block);
                return new Built(bytes, $"block 0x{block.Bid.Value:X} at offset {block.Offset}, row 2.");
            },
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var folders = pst.Store.IpmSubtree!.GetFolders();
                Checks.That(folders.Select(f => f.Nid).Distinct().Count() == folders.Count, "A folder is listed twice.");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/ltp/table-rows-in-blocks-the-file-lacks",
            Title = "A hierarchy table that claims 49 million rows in blocks the file lacks",
            Details = "sound/mixed. The TCINFO of the hierarchy table of the Inbox says the table has no columns and rows of " +
                      "4 bytes, their IDs, which lie in subnode 0x3F (hnidRows). That subnode is an XXBLOCK over 24 XBLOCKs " +
                      "naming 24,000 data blocks of 8,176 bytes: 196 MB, or 49,056,000 rows. The block B-tree has an entry " +
                      "for each of these blocks, with its size, but every entry points at the first block of the file, " +
                      "whose bytes are not those of the block named. The row index still lists the one subfolder of the " +
                      "Inbox. The file grows by less than 1 MB.",
            Expected = "Reported as damaged when the folders in the Inbox are listed, at the first block of the rows, " +
                       "without memory taken for the rows it claims: the number of rows comes from the sizes of blocks the " +
                       "file can claim without having them, so it is no ground for sizing a list or a buffer before the " +
                       "rows are read. The rest of the store reads.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["memory"],
            Affects = ["read", "copy", "report"],
            Spec = ["MS-PST 2.3.4.1", "MS-PST 2.3.4.4", "MS-PST 2.2.2.7.7.3"],
            Base = "sound/mixed",
            Origin = "Made from sound/mixed with the updater of OutlookPst, which writes the new heap, the lists of blocks and " +
                     "the subnode list; then its node database is written anew with the entries of the missing blocks added " +
                     "to the block B-tree, and without allocation maps (fAMapValid 0), which a reader does not need.",
            Build = () =>
            {
                const uint RowsNid = 0x3F;
                const int Blocks = 24_000;
                const int BlockSize = 8_176; // the most a block holds: 2,044 rows of 4 bytes
                var missing = Enumerable.Range(0, Blocks).Select(i => (Bid: new Bid(0x1000_0000UL + (ulong)i * 4), Size: BlockSize)).ToList();
                Bid top = default;
                Nid table = default;
                var changed = Edit.Change(Stores.Mixed, file =>
                {
                    var pst = file.File;
                    var updater = file.Updater;
                    var inbox = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "Inbox");
                    Checks.That(inbox.GetFolders().Count == 1, "The Inbox does not have one subfolder.");
                    if (!pst.Nodes.TryFindNode(new Nid(NidType.HierarchyTable, inbox.Nid.Index), out var node)) throw new InvalidOperationException("No hierarchy table for the Inbox.");
                    var data = pst.Nodes.ReadData(node.DataBid);
                    if (data.BlockCount != 1 || node.SubnodeBid.Value != 0) throw new InvalidOperationException("The hierarchy table of the Inbox is not one block.");

                    var heap = pst.Nodes.ReadBlock(data.GetBlockEntry(0));
                    var info = Edit.HeapItem(heap, BinaryPrimitives.ReadUInt32LittleEndian(heap.AsSpan(4)));
                    if (info[0] != TableContext.ClientSignature) throw new InvalidOperationException("No TCINFO.");
                    info[1] = 0;                                                                                   // cCols
                    for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt16LittleEndian(info[(2 + 2 * i)..], 4); // rgib: rows of 4 bytes
                    BinaryPrimitives.WriteUInt32LittleEndian(info[14..], RowsNid);                                 // hnidRows

                    var lists = missing.Chunk(1021)
                        .Select(chunk => updater.AddBlock(Edit.DataList(1, (uint)(chunk.Length * BlockSize), chunk.Select(m => m.Bid)), isInternal: true))
                        .ToList();
                    top = updater.AddBlock(Edit.DataList(2, Blocks * BlockSize, lists), isInternal: true);
                    var subnodes = SubnodeBlockBuilder.Build(updater, [new SlEntry(new Nid(RowsNid), top, new Bid(0))]);
                    table = node.Nid;
                    updater.AddNode(node.Nid, updater.AddBlock(heap), subnodes, node.ParentNid);
                });
                var bytes = Edit.Rewrite(changed, PstFormat.Unicode, Edit.Header(changed).Encoding, missing);
                return new Built(bytes, $"node 0x{table.Value:X}, subnode 0x{RowsNid:X}: XXBLOCK 0x{top.Value:X}; the blocks it lacks are " +
                                        $"0x{missing[0].Bid.Value:X} to 0x{missing[^1].Bid.Value:X}.");
            },
            Check = bytes => Edit.Read(bytes, pst =>
            {
                var inbox = pst.Store.IpmSubtree!.GetFolders().Single(f => f.Name == "Inbox");
                long before = GC.GetAllocatedBytesForCurrentThread();
                Checks.Refuses(() => inbox.GetFolders(), "damaged");
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                // A list sized from the claimed rows takes 8 bytes a row: 392 MB.
                Checks.That(allocated < 16_000_000, $"Listing the folders in the Inbox took {allocated:N0} bytes.");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/ltp/name-map-stream-of-another-type",
            Title = "A name-to-ID map whose GUID stream is no binary value",
            Details = "sound/mixed. In the property context of the name-to-ID map (NID 0x61), the record of the GUID stream " +
                      "(property 0x0002) has the type PtypInteger32 instead of PtypBinary.",
            Expected = "Reported as damaged when the named properties are read; the messages read, with their named " +
                       "properties unnamed.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Spec = ["MS-PST 2.4.7"],
            Base = "sound/mixed",
            Origin = ByHand,
            Build = () =>
            {
                var bytes = (byte[])Stores.Mixed.Clone();
                var block = Edit.Read(bytes, pst =>
                {
                    var data = pst.GetNode(Nid.NameToIdMap).ReadData();
                    if (data.BlockCount != 1) throw new InvalidOperationException("The map has more than one block.");
                    return data.GetBlockEntry(0);
                });
                var data = Edit.Block(bytes, block);
                ReadOnlySpan<byte> record = [0x02, 0x00, 0x02, 0x01];
                int at = data.IndexOf(record);
                if (at < 0 || data[(at + 1)..].IndexOf(record) >= 0) throw new InvalidOperationException("The record is not found once.");
                data[at + 2] = 0x03;
                data[at + 3] = 0x00;
                Edit.FixBlockCrc(bytes, block);
                return new Built(bytes, $"block 0x{block.Bid.Value:X} at offset {block.Offset}, byte {block.Offset + at + 2}.");
            },
        };

        yield return new Case
        {
            Id = "damaged/ltp/name-map-names-one-long-name-for-every-id",
            Title = "A name-to-ID map whose 32,768 entries all name one name of 8,190 characters",
            Details = "sound/mixed, whose name-to-ID map is replaced by one with 32,768 entries (IDs 0x8000 to 0xFFFF), each " +
                      "a string name under PS_MAPI at offset 0 of a string stream that holds one name of 16,380 bytes. Read " +
                      "for each entry, the name is 512 MB of strings from a map of 280 KB. The named properties of the " +
                      "messages of sound/mixed get that name.",
            Expected = "Reads, or reports the map as damaged; a reader keeps the name once, not once for each entry.",
            Open = Opens.Yes,
            Read = Reads.Either,
            Hazards = ["memory"],
            Spec = ["MS-PST 2.4.7"],
            Base = "sound/mixed",
            Origin = ByUpdater,
            Build = () => NameMap(Enumerable.Range(0, 0x8000).Select(i => (0u, (ushort)i)), NameStream(16 * 1024)),
            Check = bytes => Edit.Read(bytes, pst =>
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                int count = pst.NamedProperties.Count;
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Checks.That(count == 0x8000, $"The map has {count} entries.");
                Checks.That(allocated < 32 << 20, $"Reading the map took {allocated:N0} bytes.");
                return 0;
            }),
        };

        yield return new Case
        {
            Id = "damaged/ltp/name-map-names-overlap",
            Title = "A name-to-ID map whose names overlap",
            Details = "sound/mixed, whose name-to-ID map is replaced by one with 8,000 entries, each a string name at an offset " +
                      "4 bytes after the one before, in a string stream of 64 KB in which every fourth byte starts a length " +
                      "of 32 KB. So 8,000 names of 32 KB, 256 MB, overlap in 64 KB.",
            Expected = "Reported as damaged when the named properties are read: names have places of their own in the stream.",
            Open = Opens.Yes,
            Read = Reads.Damage,
            Hazards = ["memory", "amplification"],
            Spec = ["MS-PST 2.4.7"],
            Base = "sound/mixed",
            Origin = ByUpdater,
            Build = () =>
            {
                var strings = new byte[64 * 1024];
                for (int i = 0; i < strings.Length; i += 4) BinaryPrimitives.WriteUInt32LittleEndian(strings.AsSpan(i), 0x8000);
                return NameMap(Enumerable.Range(0, 8000).Select(i => ((uint)i * 4, (ushort)i)), strings);
            },
        };
    }

    private static BlockEntry HierarchyTableBlock(byte[] bytes) => Edit.Read(bytes, pst =>
    {
        var data = pst.GetNode(new Nid(NidType.HierarchyTable, pst.Store.IpmSubtree!.Nid.Index)).ReadData();
        if (data.BlockCount != 1) throw new InvalidOperationException("The hierarchy table has more than one block.");
        return data.GetBlockEntry(0);
    });

    // A string stream of the name-to-ID map holding one name of the given length in bytes.
    private static byte[] NameStream(int length)
    {
        var bytes = new byte[4 + length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)length - 4);
        bytes.AsSpan(4, length - 4).Fill((byte)'A');
        return bytes;
    }

    // sound/mixed with its name-to-ID map replaced by one whose entries give string names under PS_MAPI at the offsets given.
    private static byte[] NameMap(IEnumerable<(uint Offset, ushort Index)> names, byte[] strings)
    {
        var entries = new List<byte>();
        foreach (var (offset, index) in names)
        {
            var entry = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(entry, offset);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), (1 << 1) | 1); // PS_MAPI, a string name
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(6), index);
            entries.AddRange(entry);
        }
        var content = new PropertyContextBuilder()
            .Add(Property.Binary(PropertyTags.NameidStreamGuid, []))
            .Add(Property.Binary(PropertyTags.NameidStreamEntry, entries.ToArray()))
            .Add(Property.Binary(PropertyTags.NameidStreamString, strings))
            .Build();
        return Edit.Change(Stores.Mixed, file =>
        {
            var updater = file.Updater;
            if (!file.File.Nodes.TryFindNode(Nid.NameToIdMap, out var map)) throw new InvalidOperationException("No name-to-ID map.");
            var data = DataTreeBuilder.BuildFromBlocks(updater, content.MainBlocks);
            var subnodes = content.Subnodes.Select(sn => new SlEntry(sn.Nid, DataTreeBuilder.Build(updater, sn.Data!), new Bid(0))).ToList();
            updater.AddNode(Nid.NameToIdMap, data, subnodes.Count > 0 ? SubnodeBlockBuilder.Build(updater, subnodes) : new Bid(0), map.ParentNid);
        });
    }
}
