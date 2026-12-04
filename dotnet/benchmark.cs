// Runs the Benchmark/ tests of the three .NET projects round by round and prints the comparison.
//   dotnet run benchmark.cs -- [rounds] [site or scenario] [--data <dir>]
//   dotnet run benchmark.cs -- <data dir>      prints every run in that directory, one line per run
using System.Diagnostics;
using System.Globalization;

(string Library, string Project)[] projects =
[
    ("Selenium", "Selenium/Selenium.csproj"),
    ("Playwright", "Playwright/Playwright.csproj"),
    ("Dramaturge", "Dramaturge/DramaturgeExamples.csproj"),
];
var libraries = projects.Select(project => project.Library).ToArray();

var rounds = 5;
string? only = null;
string? report = null;
var data = Path.Combine("..", ".local", "research", "network-handler-perf-data");
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--data") data = args[++i];
    else if (int.TryParse(args[i], out var count)) rounds = count;
    else if (Directory.Exists(args[i])) report = args[i];
    else only = args[i];
}

if (report is not null)
{
    PrintTables(Directory.GetFiles(report, "*.tsv").Order().SelectMany(ReadRows).ToList(), perRun: true);
    return 0;
}

Directory.CreateDirectory(data);
var run = $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{rounds}r";
var file = Path.GetFullPath(Path.Combine(data, run + ".tsv"));
var filter = "FullyQualifiedName~.Benchmark." + only switch
{
    null => "",
    _ when only.Contains('.') || only.Contains('/') => "&Name~" + EscapeFilter(only),
    _ => EscapeFilter(only),
};

foreach (var (library, project) in projects)
{
    if (Dotnet($"build {project} -v q -nologo", null).ExitCode != 0)
    {
        Console.Error.WriteLine($"{library}: build failed");
        return 1;
    }
}

Console.WriteLine($"run {run}: {rounds} rounds, filter {filter}, rows to {file}");
var failed = false;
var runClock = Stopwatch.StartNew();
for (var round = 1; round <= rounds; round++)
{
    var roundClock = Stopwatch.StartNew();
    foreach (var (library, project) in projects)
    {
        var clock = Stopwatch.StartNew();
        var (exitCode, output) = Dotnet($"test {project} --no-build --filter \"{filter}\"", new() { ["BENCHMARK"] = file, ["BENCHMARK_RUN"] = run });
        var summary = output.Split('\n').LastOrDefault(line => line.Contains("Total:") || line.Contains("No test matches"))?.Trim() ?? "no summary";
        Console.WriteLine($"round {round}/{rounds} {library,-10} {clock.Elapsed.TotalSeconds,5:F1} s  {summary}");
        if (exitCode != 0)
        {
            failed = true;
            foreach (var line in output.Split('\n').Where(line => line.Contains("Failed ") || line.Contains("Error Message") || line.Contains("Exception"))) Console.WriteLine("    " + line.Trim());
        }
    }
    Console.WriteLine($"round {round}/{rounds} took {roundClock.Elapsed.TotalSeconds:F1} s");
}
Console.WriteLine($"run took {runClock.Elapsed.TotalSeconds:F1} s");
Console.WriteLine();

if (File.Exists(file)) PrintTables(ReadRows(file).ToList(), perRun: false);
return failed ? 1 : 0;

(int ExitCode, string Output) Dotnet(string arguments, Dictionary<string, string>? environment)
{
    var start = new ProcessStartInfo("dotnet", arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var (name, value) in environment ?? []) start.Environment[name] = value;
    using var process = Process.Start(start)!;
    var error = process.StandardError.ReadToEndAsync();
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return (process.ExitCode, output + error.Result);
}

static string EscapeFilter(string value) =>
    string.Concat(value.Select(character => @"\()&|=!~,".Contains(character) ? $@"\{character}" : character.ToString()));

static IEnumerable<Row> ReadRows(string path)
{
    var lines = File.ReadAllLines(path).Where(line => line.Length > 0).ToList();
    var columns = lines[0].Split('\t').Select((name, index) => (name, index)).ToDictionary(column => column.name, column => column.index);
    foreach (var line in lines.Skip(1))
    {
        var fields = line.Split('\t');
        string Field(string name) => fields[columns[name]];
        double Number(string name) => double.Parse(Field(name), CultureInfo.InvariantCulture);
        var test = Field("test").Split('.');
        yield return new Row(Field("run"), Field("library"), test[0], test[1], Field("site"),
            Number("dom_content_loaded_ms"), Number("load_ms"), Number("requests_seen"), Number("requests_held"), Number("hold_ms"));
    }
}

void PrintTables(List<Row> rows, bool perRun)
{
    foreach (var group in rows.GroupBy(row => (row.Scenario, row.Site)))
    {
        var variants = group.Select(row => row.Variant).Distinct().OrderBy(variant => variant == "Baseline" ? 0 : 1).ToList();
        List<string?> runs = perRun ? [.. group.Select(row => row.Run).Distinct().Order()] : [null];
        var lines = variants.SelectMany(variant => runs.Select(run => (Variant: variant, Run: run))).ToList();
        var label = perRun ? 38 : 12;

        Console.WriteLine($"{group.Key.Scenario} on {group.Key.Site}");
        Console.WriteLine("loadEventEnd ms: median [min-max] (loads), then median minus that library's own Baseline median on this site");
        Console.WriteLine("variant".PadRight(label) + string.Concat(libraries.Select(library => library.PadRight(32))));
        foreach (var (variant, run) in lines)
        {
            var cells = libraries.Select(library =>
            {
                var loads = Select(rows, group.Key.Site, library, run, group.Key.Scenario, variant).Select(row => row.Load).ToList();
                if (loads.Count == 0) return "-".PadRight(32);
                var baseline = Select(rows, group.Key.Site, library, run, "LogTest", "Baseline").Select(row => row.Load).ToList();
                var difference = baseline.Count == 0 ? "" : $"{Median(loads) - Median(baseline),+6:+0;-0;0}";
                return $"{Median(loads),5:F0} [{loads.Min():F0}-{loads.Max():F0}] ({loads.Count}) {difference}".PadRight(32);
            });
            Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
        }

        Console.WriteLine("requests seen / requests held / total hold ms, medians");
        foreach (var (variant, run) in lines)
        {
            var cells = libraries.Select(library =>
            {
                var loads = Select(rows, group.Key.Site, library, run, group.Key.Scenario, variant).ToList();
                return loads.Count == 0 ? "-".PadRight(32)
                    : $"{Median(loads.Select(row => row.Seen)),4:F0} / {Median(loads.Select(row => row.Held)),4:F0} / {Median(loads.Select(row => row.HoldMs)),7:F1}".PadRight(32);
            });
            Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
        }
        Console.WriteLine();
    }
}

static IEnumerable<Row> Select(List<Row> rows, string site, string library, string? run, string scenario, string variant) =>
    rows.Where(row => row.Site == site && row.Library == library && row.Scenario == scenario && row.Variant == variant && (run is null || row.Run == run));

static double Median(IEnumerable<double> values)
{
    var sorted = values.Order().ToList();
    return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}

record Row(string Run, string Library, string Scenario, string Variant, string Site, double DomContentLoaded, double Load, double Seen, double Held, double HoldMs);
