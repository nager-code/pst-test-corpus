using OutlookPst;
using OutlookPst.Inspection;

namespace PstTestCorpus;

/// <summary>
/// Checks a file against what its case says: OutlookPst must open it or refuse it as the case expects, read it to the
/// end within a time and memory limit, report damage where the case says there is some and none where there is
/// none, and do what the case checks beyond that.
/// </summary>
internal static class Checks
{
    private const long MaxAllocated = 1L << 30;

    public static List<string> Run(Case c, byte[] bytes)
    {
        var problems = new List<string>();
        var probe = Probe.Run(bytes, TimeSpan.FromMinutes(2));
        if (probe.Unexpected != null)
        {
            problems.Add($"OutlookPst threw what it does not throw for damage: {probe.Unexpected}");
            return problems;
        }
        if (probe.Allocated > MaxAllocated)
            problems.Add($"Reading the file took {probe.Allocated:N0} bytes of memory.");

        bool openOk = c.Open switch { Opens.Yes => probe.Opened, Opens.No => !probe.Opened, _ => true };
        if (!openOk)
            problems.Add(probe.Opened ? "OutlookPst opened the file, which the case expects to be refused."
                                      : $"OutlookPst refused the file: {probe.FirstDamage}");
        if (probe.Opened && c.Open != Opens.No)
        {
            bool readOk = c.Read switch { Reads.Complete => probe.Damaged == 0, Reads.Damage => probe.Damaged > 0, _ => true };
            if (!readOk)
                problems.Add(probe.Damaged == 0 ? "OutlookPst read the file without reporting damage."
                                                : $"OutlookPst reported damage in {probe.Damaged} place(s), first: {probe.FirstDamage}");
        }

        if (c.Check != null)
        {
            try
            {
                c.Check(bytes);
            }
            catch (Exception ex)
            {
                problems.Add($"Check: {ex.Message}");
            }
        }
        return problems;
    }

    /// <summary>The report OutlookPst makes of the file.</summary>
    public static PstReport Report(byte[] bytes, bool verifyChecksums = true) =>
        Edit.Read(bytes, pst => PstReport.Create(pst), verifyChecksums);

    public static void Verdict(byte[] bytes, PstReportVerdict expected, params string[] codes)
    {
        var report = Report(bytes);
        That(report.Verdict == expected, $"The report says {report.Verdict}, not {expected}: {Codes(report)}.");
        foreach (var code in codes)
            That(report.Findings.Any(f => f.Code == code), $"The report has no finding {code}: {Codes(report)}.");
    }

    /// <summary>Counts the folders below the top of the store and the messages in them.</summary>
    public static void Counts(byte[] bytes, int folders, int messages)
    {
        var (f, m) = Edit.Read(bytes, pst =>
        {
            var all = Cases.Ndb.AllFolders(pst).Skip(1).ToList();
            return (all.Count, all.Sum(folder => folder.EnumerateMessages().Count()));
        });
        That(f == folders && m == messages, $"The store has {m} messages in {f} folders, not {messages} in {folders}.");
    }

    /// <summary>Runs <paramref name="action"/> and expects OutlookPst to report damage with a message holding <paramref name="text"/>.</summary>
    public static void Refuses(Action action, string text)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (Probe.IsReportedDamage(ex))
        {
            That(ex.Message.Contains(text, StringComparison.OrdinalIgnoreCase), $"Damage was reported as \"{ex.Message}\", without \"{text}\".");
            return;
        }
        throw new InvalidOperationException($"OutlookPst did not report damage (\"{text}\").");
    }

    public static void That(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static string Codes(PstReport report) =>
        string.Join(", ", report.Findings.Select(f => $"{f.Code} ({f.Severity})").Distinct());
}
