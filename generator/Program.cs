using System.Diagnostics;
using System.Text;
using PstTestCorpus;

// generate: makes every file, checks it with OutlookPst, and writes files/, manifest.json and CASES.md.
// verify:   makes every file anew, checks it, and fails when files/, manifest.json or CASES.md differ from what it made.
// Both find the root of the repository from the current directory unless --root names it. --only checks only the
// cases whose IDs start with what it gives, and writes nothing.

string? command = args.Length > 0 ? args[0] : null, root = null, only = null;
for (int i = 1; i + 1 < args.Length; i += 2)
{
    if (args[i] == "--root") root = Path.GetFullPath(args[i + 1]);
    else if (args[i] == "--only") only = args[i + 1];
    else command = null;
}
if (command is not ("generate" or "verify") || args.Length % 2 == 0)
{
    Console.Error.WriteLine("Usage: generate|verify [--root <repository>] [--only <start of the IDs to check>]");
    return 2;
}
bool generate = command == "generate";
root ??= FindRoot();

var cases = Corpus.All().ToList();
var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var c in cases)
    if (!ids.Add(c.Id)) throw new InvalidOperationException($"Two cases are named {c.Id}.");

var made = new List<Made>();
int failed = 0;
foreach (var c in cases)
{
    var watch = Stopwatch.StartNew();
    Built built;
    try
    {
        built = c.Build();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"FAIL {c.Id}: the file could not be made: {ex}");
        failed++;
        continue;
    }
    made.Add(new Made(c, built.Bytes, built.Where));
    if (only != null && !c.Id.StartsWith(only, StringComparison.Ordinal)) continue;

    var problems = Checks.Run(c, built.Bytes);
    Console.WriteLine($"{(problems.Count == 0 ? "ok  " : "FAIL")} {c.Id} ({built.Bytes.Length:N0} bytes, {watch.Elapsed.TotalSeconds:N1} s)");
    foreach (var problem in problems) Console.WriteLine($"     {problem}");
    if (problems.Count > 0) failed++;
}
if (failed > 0 || only != null)
{
    Console.WriteLine(failed > 0 ? $"{failed} case(s) failed; nothing was written." : "Only some cases were checked; nothing was written.");
    return failed > 0 ? 1 : 0;
}

var outputs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
foreach (var m in made) outputs[m.Case.File] = m.Bytes;
outputs["manifest.json"] = Encoding.UTF8.GetBytes(Manifest.Json(made));
outputs["CASES.md"] = Encoding.UTF8.GetBytes(Manifest.Markdown(made));

var files = Path.Combine(root, "files");
var existing = Directory.Exists(files)
    ? Directory.EnumerateFiles(files, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).ToList()
    : [];
if (generate)
{
    foreach (var stale in existing.Where(f => !outputs.ContainsKey(f))) File.Delete(Path.Combine(root, stale));
    foreach (var (path, bytes) in outputs)
    {
        var full = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        if (!File.Exists(full) || !File.ReadAllBytes(full).AsSpan().SequenceEqual(bytes)) File.WriteAllBytes(full, bytes);
    }
    Console.WriteLine($"{made.Count} files, manifest.json and CASES.md written to {root}.");
    return 0;
}

int different = 0;
foreach (var stale in existing.Where(f => !outputs.ContainsKey(f)))
{
    Console.WriteLine($"DIFF {stale}: no case makes this file.");
    different++;
}
foreach (var (path, bytes) in outputs)
{
    var full = Path.Combine(root, path);
    if (!File.Exists(full)) Console.WriteLine($"DIFF {path}: missing.");
    else if (!File.ReadAllBytes(full).AsSpan().SequenceEqual(bytes)) Console.WriteLine($"DIFF {path}: not what the generator makes.");
    else continue;
    different++;
}
Console.WriteLine(different == 0
    ? $"{made.Count} files, manifest.json and CASES.md are what the generator makes, and OutlookPst reads each as expected."
    : $"{different} file(s) differ from what the generator makes: run it with generate.");
return different == 0 ? 0 : 1;

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "generator", "PstTestCorpus.Generator.csproj"))) return dir.FullName;
    throw new InvalidOperationException("The repository was not found above the current directory; give its root.");
}
