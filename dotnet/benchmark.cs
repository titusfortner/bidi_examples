// Runs the Benchmark/ tests of the three .NET projects round by round and prints the comparison.
//   dotnet run benchmark.cs -- [rounds] [site or scenario ...] [--data <dir>] [--grid <url>]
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
var scenarios = new List<string>();
var sites = new List<string>();
string? report = null;
string? grid = Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL");
var data = Path.Combine("..", ".local", "research", "network-handler-perf-data");
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--data") data = args[++i];
    else if (args[i] == "--grid") grid = args[++i];
    else if (int.TryParse(args[i], out var count)) rounds = count;
    else if (Directory.Exists(args[i])) report = args[i];
    else if (args[i].Contains('.') || args[i].Contains('/')) sites.Add(args[i]);
    else scenarios.Add(args[i]);
}

if (report is not null)
{
    var files = Directory.GetFiles(report, "*.tsv").Order().ToList();
    PrintTables(files.Where(path => !path.EndsWith(".requests.tsv")).SelectMany(ReadRows).ToList(), perRun: true);
    PrintRequestDifferences(files.Where(path => path.EndsWith(".requests.tsv")).SelectMany(ReadRequests).ToList());
    return 0;
}

Directory.CreateDirectory(data);
var run = $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{rounds}r{(grid is null ? "" : "-grid")}";
var file = Path.GetFullPath(Path.Combine(data, run + ".tsv"));
var filter = string.Join('&', new[]
{
    scenarios.Count == 0 ? "FullyQualifiedName~.Benchmark." : Any(scenarios.Select(scenario => "FullyQualifiedName~.Benchmark." + EscapeFilter(scenario))),
    sites.Count == 0 ? "" : Any(sites.Select(site => "Name~" + EscapeFilter(site))),
}.Where(part => part != ""));

foreach (var (library, project) in projects)
{
    if (Dotnet($"build {project} -v q -nologo", null).ExitCode != 0)
    {
        Console.Error.WriteLine($"{library}: build failed");
        return 1;
    }
}

var environment = new Dictionary<string, string> { ["BENCHMARK"] = file, ["BENCHMARK_RUN"] = run };
if (grid is not null) environment["SELENIUM_REMOTE_URL"] = grid;
Console.WriteLine($"run {run}: {rounds} rounds, filter {filter}, {(grid is null ? "local browsers" : $"grid {new Uri(grid).Authority}")}, rows to {file}");
var failed = false;
var runClock = Stopwatch.StartNew();
for (var round = 1; round <= rounds; round++)
{
    var roundClock = Stopwatch.StartNew();
    foreach (var (library, project) in projects)
    {
        var clock = Stopwatch.StartNew();
        var (exitCode, output) = Dotnet($"test {project} --no-build --filter \"{filter}\"", environment);
        var summary = output.Split('\n').LastOrDefault(line => line.Contains("Total:") || line.Contains("No test matches"))?.Trim() ?? "no summary";
        Console.WriteLine($"round {round}/{rounds} {library,-10} {clock.Elapsed.TotalSeconds,5:F1} s  {summary}");
        if (exitCode != 0)
        {
            failed = true;
            var lines = output.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Contains("Failed ") || lines[i].Contains("Exception")) Console.WriteLine("    " + lines[i].Trim());
                if (!lines[i].Contains("Error Message")) continue;
                while (++i < lines.Length && !lines[i].Contains("Stack Trace") && !lines[i].Contains("expected count")) Console.WriteLine("    " + lines[i].Trim());
            }
        }
    }
    Console.WriteLine($"round {round}/{rounds} took {roundClock.Elapsed.TotalSeconds:F1} s");
}
Console.WriteLine($"run took {runClock.Elapsed.TotalSeconds:F1} s");
Console.WriteLine();

if (File.Exists(file)) PrintTables(ReadRows(file).ToList(), perRun: false);
var requestsFile = Path.ChangeExtension(file, ".requests.tsv");
if (File.Exists(requestsFile)) PrintRequestDifferences(ReadRequests(requestsFile).ToList());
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

static string Any(IEnumerable<string> conditions) => conditions.Count() == 1 ? conditions.Single() : $"({string.Join('|', conditions)})";

static string EscapeFilter(string value) =>
    string.Concat(value.Select(character => @"\()&|=!~,".Contains(character) ? $@"\{character}" : character.ToString()));

static IEnumerable<Func<string, string>> ReadTsv(string path)
{
    var lines = File.ReadAllLines(path).Where(line => line.Length > 0).ToList();
    var columns = lines[0].Split('\t').Select((name, index) => (name, index)).ToDictionary(column => column.name, column => column.index);
    foreach (var line in lines.Skip(1))
    {
        var fields = line.Split('\t');
        yield return name => columns.TryGetValue(name, out var index) ? fields[index] : "";
    }
}

static IEnumerable<Row> ReadRows(string path) => ReadTsv(path).Select(field =>
{
    double Number(string name) => double.TryParse(field(name), CultureInfo.InvariantCulture, out var value) ? value : double.NaN;
    double Count(string name) => field("page_requests_total") == "" ? double.NaN : Number(name);
    var test = field("test").Split('.', 2);
    return new Row(field("run"), field("library"), test[0], test[1], field("site"),
        Number("dom_content_loaded_ms"), Number("load_ms"), Count("page_requests"), Count("requests_seen"), Count("requests_held"), Count("hold_ms"), Number("finish_ms"), field("viewport"), field("grid"));
});

static IEnumerable<Request> ReadRequests(string path) => ReadTsv(path).Where(field => field("before_load") == "true").Select(field =>
    new Request(field("load"), field("library"), field("test"), field("site"), field("source"), field("url"), field("blocked")));

void PrintTables(List<Row> rows, bool perRun)
{
    Console.WriteLine("viewport, innerWidth x innerHeight (rows): " + string.Join(", ", rows.GroupBy(row => (row.Library, Viewport: row.Viewport == "" ? "not recorded" : row.Viewport))
        .Select(group => $"{group.Key.Library} {group.Key.Viewport} ({group.Count()})")));
    Console.WriteLine("browsers started (rows): " + string.Join(", ", rows.GroupBy(row => row.Grid == "" ? "on this machine by the library" : $"by the grid at {row.Grid}")
        .Select(group => $"{group.Key} ({group.Count()})")));
    Console.WriteLine();
    foreach (var group in rows.GroupBy(row => (row.Scenario, row.Site)))
    {
        var methods = group.Select(row => Method(row.Variant)).Distinct().ToList();
        var variants = group.Select(row => row.Variant).Distinct()
            .OrderBy(variant => variant == "Baseline" ? 0 : 1).ThenBy(variant => methods.IndexOf(Method(variant))).ThenBy(variant => variant, StringComparer.Ordinal).ToList();
        List<string?> runs = perRun ? [.. group.Select(row => row.Run).Distinct().Order()] : [null];
        var lines = variants.SelectMany(variant => runs.Select(run => (Variant: variant, Run: run))).ToList();
        var label = lines.Max(line => $"{line.Variant} {line.Run}".Trim().Length) + 2;

        Console.WriteLine($"{group.Key.Scenario} on {group.Key.Site}");
        Console.WriteLine("loadEventEnd ms: median [min-max] (loads), then median minus that library's LogTest.Baseline load median on this site");
        PrintTimes(row => row.Load);
        if (group.Any(row => !double.IsNaN(row.Finish)))
        {
            Console.WriteLine("finish ms, from the same origin as loadEventEnd to the feature's work done (WorkTest: the last handler for a request started before the load event");
            Console.WriteLine("returned; WaitTest: the test's code has the response; MockTest: the stub's responseEnd in the page): median [min-max] (loads), then median minus that library's LogTest.Baseline load median on this site");
            PrintTimes(row => row.Finish);
        }

        Console.WriteLine("requests started before the load event: page's list / handler's list / held / total hold ms, medians");
        foreach (var (variant, run) in lines)
        {
            var cells = libraries.Select(library =>
            {
                var loads = Select(rows, group.Key.Site, library, run, group.Key.Scenario, variant).ToList();
                return loads.Count == 0 || loads.Any(row => double.IsNaN(row.Page)) ? "-".PadRight(32)
                    : $"{Median(loads.Select(row => row.Page)),3:F0} / {Median(loads.Select(row => row.Seen)),3:F0} / {Median(loads.Select(row => row.Held)),3:F0} / {Median(loads.Select(row => row.HoldMs)),6:F1}".PadRight(32);
            });
            Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
        }
        Console.WriteLine();

        void PrintTimes(Func<Row, double> time)
        {
            Console.WriteLine("variant".PadRight(label) + string.Concat(libraries.Select(library => library.PadRight(32))));
            foreach (var (variant, run) in lines)
            {
                var cells = libraries.Select(library =>
                {
                    var loads = Select(rows, group.Key.Site, library, run, group.Key.Scenario, variant).Select(time).Where(value => !double.IsNaN(value)).ToList();
                    if (loads.Count == 0) return "-".PadRight(32);
                    var baseline = Select(rows, group.Key.Site, library, run, "LogTest", "Baseline").Select(row => row.Load).ToList();
                    var difference = baseline.Count == 0 ? "" : $"{Median(loads) - Median(baseline),+6:+0;-0;0}";
                    return $"{Median(loads),5:F0} [{loads.Min():F0}-{loads.Max():F0}] ({loads.Count}) {difference}".PadRight(32);
                });
                Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
            }
        }
    }
}

void PrintRequestDifferences(List<Request> requests)
{
    foreach (var group in requests.Where(request => request.Source == "handler").GroupBy(request => (request.Test, request.Site)))
    {
        var loads = requests.Where(request => request.Test == group.Key.Test && request.Site == group.Key.Site).GroupBy(request => request.Load).ToList();
        var counts = new Dictionary<string, Dictionary<string, (int Handler, int Page, int Unblocked)>>();
        foreach (var load in loads)
        {
            var library = load.First().Library;
            var handler = load.Where(request => request.Source == "handler").Select(request => request.Url).ToHashSet();
            var page = load.Where(request => request.Source == "page").Select(request => request.Url).ToHashSet();
            var unblocked = load.Where(request => request.Blocked == "false").Select(request => request.Url).ToHashSet();
            foreach (var url in handler.Union(page).Where(url => handler.Contains(url) != page.Contains(url) || unblocked.Contains(url)))
            {
                var byLibrary = counts.TryGetValue(url, out var existing) ? existing : counts[url] = [];
                var (handlerOnly, pageOnly, notBlocked) = byLibrary.GetValueOrDefault(library);
                byLibrary[library] = (handlerOnly + (page.Contains(url) ? 0 : 1), pageOnly + (handler.Contains(url) ? 0 : 1), notBlocked + (unblocked.Contains(url) ? 1 : 0));
            }
        }

        var loadCounts = libraries.Select(library => $"{library} {loads.Count(load => load.First().Library == library)}");
        Console.WriteLine($"{group.Key.Test} on {group.Key.Site}: requests started before the load event, URLs not in both the handler's list and the page's");
        Console.WriteLine($"loads with the URL in the handler's list only (h), the page's only (p), seen but not blocked (u); loads: {string.Join(", ", loadCounts)}");
        Console.WriteLine(string.Concat(libraries.Select(library => library[..3].PadRight(8))) + "url");
        if (counts.Count == 0) Console.WriteLine("none");
        foreach (var (url, byLibrary) in counts.OrderBy(entry => entry.Key))
        {
            var cells = libraries.Select(library => byLibrary.TryGetValue(library, out var count)
                ? string.Concat(count.Handler > 0 ? $"h{count.Handler}" : "", count.Page > 0 ? $"p{count.Page}" : "", count.Unblocked > 0 ? $"u{count.Unblocked}" : "")
                : "-");
            Console.WriteLine(string.Concat(cells.Select(cell => cell.PadRight(8))) + (url.Length > 120 ? url[..117] + "..." : url));
        }
        Console.WriteLine();
    }
}

static string Method(string variant) => variant.Split('(')[0];

static IEnumerable<Row> Select(List<Row> rows, string site, string library, string? run, string scenario, string variant) =>
    rows.Where(row => row.Site == site && row.Library == library && row.Scenario == scenario && row.Variant == variant && (run is null || row.Run == run));

static double Median(IEnumerable<double> values)
{
    var sorted = values.Order().ToList();
    return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}

record Row(string Run, string Library, string Scenario, string Variant, string Site, double DomContentLoaded, double Load, double Page, double Seen, double Held, double HoldMs, double Finish, string Viewport, string Grid);

record Request(string Load, string Library, string Test, string Site, string Source, string Url, string Blocked);
