namespace PstTestCorpus;

/// <summary>A file as a case makes it, and where in it the damage is.</summary>
internal sealed record Built(byte[] Bytes, string? Where = null)
{
    public static implicit operator Built(byte[] bytes) => new(bytes);
}

/// <summary>What a careful reader does when it opens the file.</summary>
internal enum Opens
{
    /// <summary>The file opens: its header is read and its B-trees are found.</summary>
    Yes,

    /// <summary>The file is refused as damaged or as no PST at all.</summary>
    No,

    /// <summary>Either is right: a reader may refuse the file at once or meet the damage later.</summary>
    Either,
}

/// <summary>What a careful reader meets when it reads everything the file holds.</summary>
internal enum Reads
{
    /// <summary>Everything reads, and nothing is to be reported.</summary>
    Complete,

    /// <summary>The reader meets damage, reports it as such and goes on with the rest, or stops.</summary>
    Damage,

    /// <summary>Either is right; which one depends on how far the reader looks.</summary>
    Either,
}

/// <summary>
/// One file of the collection: how it is made, what is in it or wrong with it, and what a reader should do with it.
/// </summary>
internal sealed class Case
{
    /// <summary>The path below <c>files/</c>, without the extension: <c>damaged/ndb/nbt-page-points-to-itself</c>.</summary>
    public required string Id { get; init; }

    /// <summary>One line on what the file is.</summary>
    public required string Title { get; init; }

    /// <summary>What the file holds, or what is wrong with it and where: enough to find it in the bytes.</summary>
    public required string Details { get; init; }

    /// <summary>What a reader, or a program that copies or changes the file, should do with it.</summary>
    public required string Expected { get; init; }

    public required Opens Open { get; init; }

    public Reads Read { get; init; } = Reads.Complete;

    /// <summary>
    /// What a program that follows the file without checks runs into: <c>loop</c>, <c>recursion</c>,
    /// <c>memory</c> (an allocation the file asks for without having the bytes), <c>amplification</c> (work or
    /// output far beyond the size of the file), <c>overwrite</c> (a change in place writes over data in use),
    /// <c>terminal</c> (text that steers a terminal or forges lines), <c>path</c> (names that lead out of a
    /// folder when used as file names).
    /// </summary>
    public string[] Hazards { get; init; } = [];

    /// <summary>What the case is for: <c>read</c>, <c>copy</c>, <c>change</c> (in place), <c>export</c>, <c>report</c>.</summary>
    public string[] Affects { get; init; } = ["read"];

    /// <summary>The sections of MS-PST (or another specification) the case is about.</summary>
    public string[] Spec { get; init; } = [];

    /// <summary>The case whose file this one was made from, if any.</summary>
    public string? Base { get; init; }

    /// <summary>How the file came to be, for the manifest.</summary>
    public required string Origin { get; init; }

    /// <summary>Makes the file; says where the damage is, when that depends on how the base file came out.</summary>
    public required Func<Built> Build { get; init; }

    /// <summary>What OutlookPst does with the file beyond the read every case gets; throws when it does otherwise.</summary>
    public Action<byte[]>? Check { get; init; }

    public string Kind => Id[..Id.IndexOf('/')];

    public string File => $"files/{Id}.pst";
}
