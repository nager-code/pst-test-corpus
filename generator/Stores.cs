using OutlookPst;
using OutlookPst.Ltp;
using OutlookPst.Messaging;

namespace PstTestCorpus;

/// <summary>
/// The stores the files are made from, written by the writer of OutlookPst. Every value that would change from one run
/// to the next is given: the IDs of the store and its messages, and every time. So each store is the same, to the
/// byte, on every run.
/// </summary>
internal static class Stores
{
    public static readonly DateTime When = new(2026, 3, 14, 9, 15, 0, DateTimeKind.Utc);

    /// <summary>The size of the attachment of <see cref="HugeAttachment"/>: above what one XBLOCK addresses.</summary>
    public const int HugeAttachmentLength = 9 * 1024 * 1024 + 12_345;

    private static readonly Dictionary<string, byte[]> Written = [];

    /// <summary>A little of everything: folders, mails with recipients and attachments, an attached mail, HTML, a contact, an appointment.</summary>
    public static byte[] Mixed => Once("mixed", () => Write(1, top =>
    {
        var inbox = top.AddFolder("Inbox");
        inbox.SpecialFolder = SpecialFolder.Inbox;

        var invoice = Mail("Invoice März", read: false);
        invoice.Body = "Dear Erica,\r\nthe invoice for March is attached.\r\nGrüße";
        invoice.Recipients.Add(new RecipientItem { DisplayName = "Erica", EmailAddress = "erica@example.com", RecipientType = PropertyTags.RecipTypeTo });
        invoice.Recipients.Add(new RecipientItem { DisplayName = "Bob", EmailAddress = "bob@example.com", RecipientType = PropertyTags.RecipTypeCc });
        invoice.DisplayTo = "Erica";
        invoice.DisplayCc = "Bob";
        invoice.Categories.AddRange(["Finance", "Blue category"]);
        invoice.Attachments.Add(new AttachmentItem { FileName = "invoice.pdf", Content = Noise(100_000, seed: 1), MimeType = "application/pdf" });
        invoice.Attachments.Add(new AttachmentItem { FileName = "empty.txt", Content = [] });
        inbox.AddMessage(invoice);

        var html = Mail("Newsletter", read: true);
        html.BodyHtml = "<html><body><p>Hello <b>world</b></p></body></html>";
        inbox.AddMessage(html);

        var forwarded = Mail("Original question", read: true);
        forwarded.Attachments.Add(new AttachmentItem { FileName = "notes.txt", Content = "inner"u8.ToArray() });
        var forward = Mail("Fwd: Original question", read: true);
        forward.Attachments.Add(new AttachmentItem { FileName = "Original question", EmbeddedMessage = forwarded });
        inbox.AddFolder("Projects").AddMessage(forward);

        top.AddFolder("Archive");
        top.AddFolder("Old");
        var sent = top.AddFolder("Sent Items");
        sent.SpecialFolder = SpecialFolder.SentItems;
        sent.AddMessage(Mail("Re: Plan 2027", read: true));

        var contacts = top.AddFolder("Contacts");
        contacts.ContainerClass = "IPF.Contact";
        contacts.AddMessage(Dated(new ContactItem
        {
            DisplayName = "Erica Mustermann",
            GivenName = "Erica",
            Surname = "Mustermann",
            Email = "erica@example.com",
        }.ToMessageItem()));

        var calendar = top.AddFolder("Calendar");
        calendar.ContainerClass = "IPF.Appointment";
        calendar.AddMessage(Dated(new AppointmentItem { Subject = "Review", StartUtc = When, EndUtc = When.AddHours(1) }.ToMessageItem()));
    }));

    /// <summary>
    /// The structures only many items bring: B-trees of several levels, a folder whose contents table keeps its rows in
    /// subnodes, a message with more subnodes than one SLBLOCK holds, a message whose heap spans many blocks.
    /// </summary>
    public static byte[] Large => Once("large", () => Write(2, top =>
    {
        var bulk = top.AddFolder("Bulk");
        for (int i = 0; i < 1200; i++)
            bulk.AddMessage(Mail($"Message {i:D4}", read: i % 3 == 0));

        var big = top.AddFolder("Big");
        var attachments = Mail("Many attachments", read: true);
        for (int i = 0; i < 400; i++)
            attachments.Attachments.Add(new AttachmentItem { FileName = $"part{i:D3}.bin", Content = Noise(64 + i, seed: 100 + i) });
        big.AddMessage(attachments);

        var wide = Mail("Many properties", read: true);
        for (int i = 0; i < 40; i++)
            wide.Properties.Add(Property.Binary((ushort)(0x6600 + i), Noise(3000, seed: 1000 + i)));
        big.AddMessage(wide);
    }));

    /// <summary>One mail with an attachment of 9 MB, which takes an XXBLOCK (a list of lists of blocks).</summary>
    public static byte[] HugeAttachment => Once("huge-attachment", () => Write(3, top =>
    {
        var mail = Mail("Large attachment", read: true);
        mail.Attachments.Add(new AttachmentItem { FileName = "large.bin", Content = Lines(HugeAttachmentLength) });
        top.AddFolder("Big").AddMessage(mail);
    }));

    /// <summary>Writes a store; the IDs it needs are taken from <paramref name="seed"/> and a counter.</summary>
    public static byte[] Write(int seed, Action<FolderItem> compose, string displayName = "Personal Folders")
    {
        long next = 0;
        var store = new StoreWriter
        {
            StoreDisplayName = displayName,
            NewGuid = () => new Guid(seed, 0x7E57, 0x0C09, BitConverter.GetBytes(next++)),
        };
        compose(store.IpmSubtree);
        var file = new MemoryStream();
        using (var output = new OutlookPst.Foundation.PstOutputStream(file))
            store.Write(output);
        return file.ToArray();
    }

    public static MessageItem Mail(string subject, bool read) => Dated(new MessageItem
    {
        Subject = subject,
        Body = subject,
        SenderName = "Alice",
        SenderEmail = "alice@example.com",
        Flags = read ? PropertyTags.MsgFlagRead : 0,
    });

    /// <summary>Gives a message the times that would otherwise be the time it was made. An appointment is delivered at its start.</summary>
    public static MessageItem Dated(MessageItem message)
    {
        if (message.MessageClass != "IPM.Appointment") message.DeliveryTimeUtc = When;
        message.SubmitTimeUtc = message.CreationTimeUtc = message.LastModificationTimeUtc = When;
        return message;
    }

    /// <summary>Bytes that look random, from a seed: the same on every run and every platform (SplitMix64).</summary>
    public static byte[] Noise(int length, int seed)
    {
        var bytes = new byte[length];
        ulong state = (ulong)seed * 0x9E3779B97F4A7C15UL + 1;
        for (int i = 0; i < length; i += 8)
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            for (int j = 0; j < 8 && i + j < length; j++) bytes[i + j] = (byte)(z >> (8 * j));
        }
        return bytes;
    }

    /// <summary>
    /// Lines of 64 bytes, each starting with its offset in hex: a reader that puts the blocks of a value in the wrong
    /// order shows it in the text, and the bytes pack small.
    /// </summary>
    public static byte[] Lines(int length)
    {
        var bytes = new byte[length];
        var line = new byte[64];
        for (int at = 0; at < length; at += 64)
        {
            var text = $"{at:X8} The PST test corpus, line by line, for a value of many blocks.";
            for (int i = 0; i < 63; i++) line[i] = i < text.Length ? (byte)text[i] : (byte)'.';
            line[63] = (byte)'\n';
            line.AsSpan(0, Math.Min(64, length - at)).CopyTo(bytes.AsSpan(at));
        }
        return bytes;
    }

    private static byte[] Once(string name, Func<byte[]> write)
    {
        lock (Written)
        {
            if (!Written.TryGetValue(name, out var bytes)) Written[name] = bytes = write();
            return bytes;
        }
    }
}
