namespace PstTestCorpus;

/// <summary>Every case of the collection, in the order of the manifest.</summary>
internal static class Corpus
{
    public static IEnumerable<Case> All() =>
        Cases.Sound.All()
            .Concat(Cases.Hostile.All())
            .Concat(Cases.Files.All())
            .Concat(Cases.Ndb.All())
            .Concat(Cases.Ltp.All())
            .Concat(Cases.Values.All());
}
