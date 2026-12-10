using System.Buffers.Binary;
using OutlookPst;
using OutlookPst.Foundation;
using OutlookPst.Messaging;
using OutlookPst.Ndb;

namespace PstTestCorpus;

/// <summary>
/// The tools the damage is made with: reading a file from its bytes, changing it in place through the updater of
/// OutlookPst (which keeps the reference counts and maps right, so that only the damage meant is in the file), and
/// changing bytes by hand, with the checksums made to fit again.
/// </summary>
/// <remarks>
/// The updater counts a block it adds as referred to once; each further reference to it, and each new reference to a
/// block the file has, is added with <see cref="NdbUpdater.AddReference"/>.
/// </remarks>
internal static class Edit
{
    // A Unicode page has 512 bytes: entries from 0, then cEnt (488), cEntMax, cbEnt, cLevel (491), and the trailer at
    // 496: ptype, ptypeRepeat, wSig, dwCRC (500) over the 496 bytes before it, bid (504).
    public const int PageEntryCount = 488;
    public const int PageLevel = 491;

    /// <summary>Reads the file from its bytes.</summary>
    public static T Read<T>(byte[] bytes, Func<PstFile, T> read, bool verifyChecksums = true)
    {
        using var pst = PstFile.Open(new MemoryStream(bytes, writable: false), options: new PstReadOptions { VerifyChecksums = verifyChecksums });
        return read(pst);
    }

    /// <summary>Changes a copy of the file in place with the updater of OutlookPst and returns the bytes it then has.</summary>
    public static byte[] Change(byte[] bytes, Action<PstExportSession.InPlaceFile> change)
    {
        var path = TempFile();
        try
        {
            File.WriteAllBytes(path, bytes);
            using (var file = PstExportSession.InPlaceFile.Open(path, handle => new UpdateTarget(handle, ownsHandle: false)))
            {
                change(file);
                file.Updater.Commit();
            }
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A file of nothing but blocks and nodes: a node database without a store above it.</summary>
    public static byte[] Nodes(Action<NdbWriter> fill)
    {
        var file = new MemoryStream();
        using (var output = new PstOutputStream(file))
        {
            var writer = new NdbWriter(output);
            fill(writer);
            writer.Finalize();
        }
        return file.ToArray();
    }

    /// <summary>
    /// The same file with its node database written anew in another format or block encoding, and with the blocks it
    /// lacks, if any: entries of the block B-tree without bytes of their own (see <see cref="NdbRewriter"/>).
    /// </summary>
    public static byte[] Rewrite(byte[] bytes, PstFormat format, BlockEncoding encoding, IReadOnlyCollection<(Bid Bid, int Size)>? missing = null)
    {
        var source = TempFile();
        var target = TempFile();
        try
        {
            File.WriteAllBytes(source, bytes);
            NdbRewriter.Rewrite(source, target, format, encoding, missing);
            return File.ReadAllBytes(target);
        }
        finally
        {
            File.Delete(source);
            File.Delete(target);
        }
    }

    public static PstHeader Header(byte[] bytes) => HeaderReader.Read(bytes.AsSpan(0, HeaderReader.ReadSize), verifyChecksums: true);

    /// <summary>The two CRCs of a Unicode header: dwCRCPartial (at 4, over 471 bytes from 8) and dwCRCFull (at 524, over 516).</summary>
    public static void FixHeaderChecksums(byte[] bytes)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), Crc.Compute(bytes.AsSpan(8, 471)));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(524), Crc.Compute(bytes.AsSpan(8, 516)));
    }

    public static void FixPageCrc(byte[] bytes, long ib) =>
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan((int)ib + 500), Crc.Compute(bytes.AsSpan((int)ib, 496)));

    /// <summary>A Unicode block ends its span with a trailer: cb, wSig, dwCRC over the cb bytes of data, bid.</summary>
    public static void FixBlockCrc(byte[] bytes, BlockEntry block)
    {
        long trailer = block.Offset + NdbFormat.TotalBlockSize(block.StoredSize) - 16;
        if (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan((int)trailer)) != block.StoredSize)
            throw new InvalidOperationException($"The trailer of block {block.Bid} is not where it was expected.");
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan((int)trailer + 4), Crc.Compute(bytes.AsSpan((int)block.Offset, block.StoredSize)));
    }

    /// <summary>The bytes of a block as they are in the file, which is not encoded.</summary>
    public static Span<byte> Block(byte[] bytes, BlockEntry block) => bytes.AsSpan((int)block.Offset, block.StoredSize);

    /// <summary>An item of a heap of one block (MS-PST 2.3.1): the page map at ibHnpm gives where each item starts and ends.</summary>
    public static Span<byte> HeapItem(Span<byte> heap, uint hid)
    {
        int map = BinaryPrimitives.ReadUInt16LittleEndian(heap);
        int index = (int)((hid >> 5) & 0x7FF);
        int start = BinaryPrimitives.ReadUInt16LittleEndian(heap[(map + 4 + 2 * (index - 1))..]);
        int end = BinaryPrimitives.ReadUInt16LittleEndian(heap[(map + 4 + 2 * index)..]);
        return heap[start..end];
    }

    /// <summary>An XBLOCK (level 1) or XXBLOCK (level 2) naming the given blocks (MS-PST 2.2.2.8.3.2).</summary>
    public static byte[] DataList(int level, uint total, IEnumerable<Bid> ids)
    {
        var list = ids.ToList();
        var bytes = new byte[8 + list.Count * 8];
        bytes[0] = 0x01;
        bytes[1] = (byte)level;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)list.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), total);
        for (int i = 0; i < list.Count; i++) BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8 + i * 8), list[i].Value);
        return bytes;
    }

    private static readonly string Work = Path.Combine(Path.GetTempPath(), $"pst-test-corpus-{Environment.ProcessId}");

    private static string TempFile()
    {
        Directory.CreateDirectory(Work);
        return Path.Combine(Work, $"{Guid.NewGuid():N}.pst");
    }
}
