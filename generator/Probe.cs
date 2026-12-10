using OutlookPst;
using OutlookPst.Foundation;
using OutlookPst.Ltp;
using OutlookPst.Messaging;
using OutlookPst.Ndb;

namespace PstTestCorpus;

/// <summary>What OutlookPst met reading a file to the end.</summary>
internal sealed record ProbeResult(bool Opened, int Read, int Damaged, string? FirstDamage, Exception? Unexpected, long Allocated);

/// <summary>
/// Reads everything of a file with OutlookPst, as a careful reader would: every node of the node B-tree as a property
/// or table context, the name-to-ID map, and everything the messaging API offers. Damage OutlookPst reports ends only
/// the object it was found in; the read goes on with the next. Any other exception is a fault of OutlookPst or of
/// the case, and so is a read that does not end in time.
/// </summary>
internal static class Probe
{
    public static ProbeResult Run(byte[] bytes, TimeSpan limit)
    {
        ProbeResult? result = null;
        var thread = new Thread(() => result = RunCore(bytes), 16 * 1024 * 1024) { IsBackground = true };
        thread.Start();
        if (!thread.Join(limit))
            return new ProbeResult(false, 0, 0, null, new TimeoutException($"Reading the file did not end within {limit.TotalSeconds:N0} s."), 0);
        return result!;
    }

    private static ProbeResult RunCore(byte[] bytes)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        int read = 0, damaged = 0;
        string? first = null;
        Exception? unexpected = null;
        void Try(Action action)
        {
            if (unexpected != null) return;
            try
            {
                action();
                read++;
            }
            catch (Exception ex) when (IsReportedDamage(ex))
            {
                damaged++;
                first ??= ex.Message;
            }
            catch (Exception ex)
            {
                unexpected = ex;
            }
        }

        PstFile? pst = null;
        try
        {
            pst = PstFile.Open(new MemoryStream(bytes, writable: false), options: new PstReadOptions { MaxValueLength = 64 * 1024 * 1024 });
        }
        catch (Exception ex) when (IsReportedDamage(ex))
        {
            return new ProbeResult(false, 0, 1, ex.Message, null, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        catch (Exception ex)
        {
            return new ProbeResult(false, 0, 0, null, ex, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        using (pst)
        {
            // The node database: every node the node B-tree lists.
            Try(() =>
            {
                foreach (var entry in pst.Nodes.EnumerateNodes())
                    Try(() => Node(pst.Nodes.OpenNode(entry), entry.Nid));
            });
            Try(() => _ = pst.NamedProperties.Count);
            Api(pst, Try);
        }
        return new ProbeResult(true, read, damaged, first, unexpected, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>True for the exceptions OutlookPst throws for a damaged file.</summary>
    public static bool IsReportedDamage(Exception ex) => ex is PstFormatException or PstValueTooLargeException;

    private static void Node(Node node, Nid nid)
    {
        switch (nid.Type)
        {
            case NidType.NormalFolder:
            case NidType.SearchFolder:
            case NidType.NormalMessage:
            case NidType.AssocMessage:
                Object(node, 0);
                break;
            case NidType.Internal when nid == Nid.MessageStore || nid == Nid.NameToIdMap:
                Values(PropertyContext.Read(node).Values);
                break;
            case NidType.HierarchyTable:
            case NidType.ContentsTable:
            case NidType.AssocContentsTable:
            case NidType.SearchContentsTable:
                Table(node);
                break;
        }
    }

    // A folder, message or attachment: its properties and the tables and objects in its subnodes.
    private static void Object(Node node, int depth)
    {
        var pc = PropertyContext.Read(node);
        Values(pc.Values);
        if (node.SubnodeBid.Value == 0) return;
        foreach (var nid in node.SubnodeIds)
        {
            var sub = node.GetSubnode(nid);
            if (nid.Type is NidType.RecipientTable or NidType.AttachmentTable) Table(sub);
            else if (nid.Type == NidType.Attachment) Object(sub, depth);
        }
        if (depth < 8 && pc.TryGetValue(0x3701, out var data) && data.Type == PropertyType.Object)
            Object(data.GetObjectNode(), depth + 1);
    }

    private static void Table(Node node)
    {
        var tc = TableContext.Read(node);
        foreach (var row in tc.Rows) Values(row.Values);
    }

    private static void Values(IEnumerable<PropertyValue> values)
    {
        foreach (var value in values)
        {
            if (value.Length > 4096)
            {
                using var stream = value.OpenRead();
                stream.CopyTo(Stream.Null);
            }
            else
            {
                _ = value.ToObject();
            }
        }
    }

    // Everything the messaging API offers, folder by folder and message by message.
    private static void Api(PstFile pst, Action<Action> Try)
    {
        PstStore? store = null;
        Try(() => store = pst.Store);
        if (store == null) return;
        Try(() =>
        {
            _ = store.DisplayName;
            _ = store.IpmSubtree?.Name;
            foreach (var kind in Enum.GetValues<SpecialFolder>())
                _ = store.GetSpecialFolder(kind)?.Name;
        });

        var seen = new HashSet<uint>();
        var folders = new Stack<PstFolder>();
        folders.Push(store.RootFolder);
        while (folders.Count > 0)
        {
            var folder = folders.Pop();
            if (!seen.Add(folder.Nid.Value)) continue;
            Try(() =>
            {
                _ = (folder.Name, folder.ContainerClass, folder.ContentCount, folder.UnreadCount, folder.HasSubfolders);
                _ = (folder.IsHidden, folder.SpecialFolder, folder.Parent?.Nid);
            });
            Try(() =>
            {
                foreach (var summary in folder.EnumerateMessages())
                    Try(() => Message(summary, Try));
            });
            Try(() =>
            {
                foreach (var summary in folder.EnumerateAssociatedMessages())
                    Try(() => Message(summary, Try));
            });
            Try(() =>
            {
                foreach (var child in folder.GetFolders()) folders.Push(child);
            });
        }
    }

    private static void Message(PstMessageSummary summary, Action<Action> Try)
    {
        _ = (summary.MessageClass, summary.Subject, summary.SenderName, summary.DisplayTo, summary.DisplayCc);
        _ = (summary.SentTime, summary.ReceivedTime, summary.LastModificationTime, summary.Size, summary.Flags);
        Content(summary.Open(), 0, Try);
    }

    private static void Content(PstMessage message, int depth, Action<Action> Try)
    {
        Try(() =>
        {
            _ = (message.MessageClass, message.Subject, message.From?.SmtpAddress, message.DisplayTo, message.DisplayCc);
            _ = (message.SentTime, message.ReceivedTime, message.CreationTime, message.LastModificationTime, message.Size);
            _ = (message.Flags, message.IsRead, message.HasAttachments, message.Importance, message.Categories, message.BodyFormat);
            foreach (var value in message.Properties.Values) _ = value.ToObject();
        });
        Try(() => message.GetBodyText());
        Try(() => message.GetBodyHtml());
        Try(() => message.GetBodyRtf());
        Try(() =>
        {
            foreach (var recipient in message.GetRecipients())
                _ = (recipient.Type, recipient.DisplayName, recipient.SmtpAddress);
        });
        IReadOnlyList<PstAttachment> attachments = [];
        Try(() => attachments = message.GetAttachments());
        foreach (var attachment in attachments)
        {
            Try(() =>
            {
                _ = (attachment.Method, attachment.FileName, attachment.DisplayName, attachment.MimeType, attachment.Size);
                if (attachment.IsMessage)
                {
                    // The API reads attached messages to 100 deep, deeper than the writer goes.
                    Content(attachment.OpenMessage(), depth + 1, Try);
                    return;
                }
                using var stream = attachment.OpenRead();
                stream.CopyTo(Stream.Null);
            });
        }
    }
}
