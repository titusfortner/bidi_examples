// Runs the Benchmark/ tests of the three .NET projects round by round and prints the comparison.
//   dotnet run benchmark.cs -- [rounds] [site or scenario ...] [--data <dir>] [--chrome <binary>] [--browser chrome|firefox] [--busy]
//                              [--grid <url> | --latency [<ms>[,<ms>...]]] [--run <name>] [--first-round <n>]
// --browser firefox runs Selenium and Dramaturge on the Firefox and geckodriver that BENCHMARK_FIREFOX and BENCHMARK_GECKODRIVER name,
// and Playwright on its own patched Firefox, which it cannot drive through a grid.
// --latency starts a Selenium Grid (the jar SELENIUM_SERVER_JAR names) and Playwright's own server behind Toxiproxy, runs every round
// at each round-trip latency, and adds Playwright-server: Playwright connected to its server instead of the grid.
// --run and --first-round let rounds run on separate machines join one run, each round still compared within its machine.
//   dotnet run benchmark.cs -- <data dir>      prints every run in that directory and below, one line per run
//   dotnet run benchmark.cs -- --serve         serves only the control page, for running a test by hand
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

const string Header = "run\tload\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\tpage_requests\trequests_seen\trequests_held\thold_ms\tpage_requests_total\trequests_seen_total\tfinish_ms\tviewport\tgrid\tlatency_ms\tlaunch\tbrowser_binary\tround\tposition\tnavigated_ms\tnext_command_ms\thandler_errors\toutcome\tuser_context";
const string ErrorsHeader = "run\tload\tlibrary\ttest\tsite\terror";
string[] keys = ["Selenium", "Selenium-uc", "Playwright", "Playwright-server", "Dramaturge", "Dramaturge-cd"];

var rounds = 5;
var firstRound = 1;
string? runName = null;
var scenarios = new List<string>();
var sites = new List<string>();
string? report = null;
var serve = false;
var busy = false;
string[]? only = null;
string? grid = Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL");
string? chrome = Environment.GetEnvironmentVariable("BENCHMARK_CHROME");
var browserName = "chrome";
int[] latencies = [];
var data = Path.Combine("..", ".local", "research", "network-handler-perf-data");
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--data") data = args[++i];
    else if (args[i] == "--grid") grid = args[++i];
    else if (args[i] == "--chrome") chrome = args[++i];
    else if (args[i] == "--browser") browserName = args[++i];
    else if (args[i] == "--busy") busy = true;
    else if (args[i] == "--runners") only = args[++i].Split(',');
    else if (args[i] == "--latency") latencies = i + 1 < args.Length && Regex.IsMatch(args[i + 1], @"^\d+(,\d+)*$") ? [.. args[++i].Split(',').Select(int.Parse)] : [0, 50, 100, 150];
    else if (args[i] == "--serve") serve = true;
    else if (args[i] == "--run") runName = args[++i];
    else if (args[i] == "--first-round") firstRound = int.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (int.TryParse(args[i], out var count)) rounds = count;
    else if (Directory.Exists(args[i])) report = args[i];
    else if (Regex.IsMatch(args[i], @"^[A-Z]\w*(\.[A-Z]\w*)?$")) scenarios.Add(args[i]);
    else if (args[i].Contains('.') || args[i].Contains('/')) sites.Add(args[i]);
    else scenarios.Add(args[i]);
}

if (report is not null)
{
    var files = Directory.GetFiles(report, "*.tsv", SearchOption.AllDirectories).Order().ToList();
    var reportRows = files.Where(path => !path.EndsWith(".requests.tsv") && !path.EndsWith(".errors.tsv") && !path.EndsWith(".server.tsv")).SelectMany(ReadRows).ToList();
    PrintTables(reportRows, perRun: true, expected: null);
    PrintRequestDifferences(files.Where(path => path.EndsWith(".requests.tsv")).SelectMany(ReadRequests).ToList(), reportRows);
    PrintKinds(files.Where(path => path.EndsWith(".requests.tsv")).ToList(), files.Where(path => path.EndsWith(".server.tsv")).ToList(), reportRows);
    return 0;
}

const int controlPort = 8740;
if (serve)
{
    using var page = ServeControlPage();
    if (!page.IsListening) return 1;
    Console.WriteLine($"control page at http://127.0.0.1:{controlPort}/control/burst/10 and /control/chain/10 until stopped");
    await Task.Delay(Timeout.Infinite);
}

var jar = Environment.GetEnvironmentVariable("SELENIUM_SERVER_JAR");
if (latencies.Length > 0 && (grid is not null || !File.Exists(jar)))
{
    Console.Error.WriteLine(grid is not null ? "--latency starts its own grid: give no --grid and unset SELENIUM_REMOTE_URL" : "--latency needs SELENIUM_SERVER_JAR set to a selenium-server jar");
    return 1;
}

string binary, driver, browserVersion;
if (browserName == "firefox")
{
    // One stock Firefox build and its geckodriver for Selenium and Dramaturge; Playwright brings its own Firefox.
    var firefox = Environment.GetEnvironmentVariable("BENCHMARK_FIREFOX");
    var geckodriver = Environment.GetEnvironmentVariable("BENCHMARK_GECKODRIVER");
    if (firefox is null || !File.Exists(firefox) || geckodriver is null || !File.Exists(geckodriver))
    {
        Console.Error.WriteLine("--browser firefox needs BENCHMARK_FIREFOX and BENCHMARK_GECKODRIVER set to a Firefox binary and a geckodriver on this machine");
        return 1;
    }
    (binary, driver) = (firefox, geckodriver);
    browserVersion = Regex.Match(Command(firefox, "--version"), @"\d+\.\d+(\.\d+)?").Value;
}
else if (browserName == "chrome")
{
    // One Chrome for Testing build for all three libraries, with the chromedriver of the same version; nothing is downloaded.
    if (chrome is null || !File.Exists(chrome))
    {
        Console.Error.WriteLine("set BENCHMARK_CHROME (or --chrome) to a Chrome for Testing binary on this machine, for example one under ~/.cache/selenium/chrome/ or ~/Library/Caches/dramaturge/chrome/");
        return 1;
    }
    var chromeVersion = Regex.Match(Command(chrome, "--version"), @"\d+\.\d+\.\d+\.\d+").Value;
    var chromedriver = Environment.GetEnvironmentVariable("BENCHMARK_CHROMEDRIVER")
        ?? Directory.GetDirectories(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "selenium", "chromedriver"))
            .Select(platform => Path.Combine(platform, chromeVersion, "chromedriver")).FirstOrDefault(File.Exists);
    var chromedriverVersion = chromedriver is null ? "" : Regex.Match(Command(chromedriver, "--version"), @"\d+\.\d+\.\d+\.\d+").Value;
    if (chromedriver is null || chromedriverVersion != chromeVersion)
    {
        Console.Error.WriteLine($"no chromedriver {chromeVersion} for {chrome}: set BENCHMARK_CHROMEDRIVER to one (found {chromedriver ?? "none"} {chromedriverVersion})");
        return 1;
    }
    (binary, driver, browserVersion) = (chrome, chromedriver, chromeVersion);
}
else
{
    Console.Error.WriteLine($"--browser takes chrome or firefox, not {browserName}");
    return 1;
}

if (firstRound < 1 || (runName is not null && !Regex.IsMatch(runName, @"^[A-Za-z0-9][A-Za-z0-9._-]*$")))
{
    Console.Error.WriteLine("--first-round takes a positive number and --run a name of letters, digits, '.', '_' and '-'");
    return 1;
}
Directory.CreateDirectory(data);
var run = runName ?? $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{rounds}r{(latencies.Length > 0 ? "-latency" : grid is null ? "" : "-grid")}";
var file = Path.GetFullPath(Path.Combine(data, run + ".tsv"));
if (File.Exists(file))
{
    Console.Error.WriteLine($"{file} exists: a run's rows go in a file of their own");
    return 1;
}
var lastRound = firstRound + rounds - 1;
string Beside(string extension) => Path.ChangeExtension(file, extension);
var filter = string.Join('&', new[]
{
    scenarios.Count == 0 ? "FullyQualifiedName~.Benchmark." : Any(scenarios.Select(scenario => "FullyQualifiedName~.Benchmark." + EscapeFilter(scenario))),
    sites.Count == 0 ? "" : Any(sites.Select(site => "Name~" + EscapeFilter(site))),
}.Where(part => part != ""));

var meta = new JsonObject
{
    ["run"] = run,
    ["command_line"] = string.Join(' ', args),
    ["started"] = DateTimeOffset.UtcNow.ToString("O"),
    ["rounds"] = rounds,
    ["first_round"] = firstRound,
    ["filter"] = filter,
    ["latencies_ms"] = new JsonArray([.. latencies.Select(latency => (JsonNode)latency)]),
    ["repo"] = new JsonObject
    {
        ["commit"] = Command("git", "rev-parse HEAD").Trim(),
        ["clean"] = Command("git", "status --porcelain").Trim() == "",
        ["status"] = Command("git", "status --porcelain").Trim(),
    },
    ["machine"] = MachineFacts(),
    ["hosted_runner"] = HostedRunner(),
    ["dotnet"] = new JsonObject { ["sdk"] = Command("dotnet", "--version").Trim(), ["runtime"] = RuntimeInformation.FrameworkDescription },
    ["libraries"] = new JsonObject
    {
        ["Selenium"] = PackageVersion("Selenium/Selenium.csproj", "Selenium.WebDriver"),
        ["Playwright"] = PackageVersion("Playwright/Playwright.csproj", "Microsoft.Playwright"),
        ["Dramaturge"] = PackageVersion("Dramaturge/DramaturgeExamples.csproj", "Dramaturge"),
        ["MSTest"] = PackageVersion("Selenium/Selenium.csproj", "MSTest"),
    },
    ["browser"] = new JsonObject { ["name"] = browserName, ["binary"] = binary, ["version"] = Command(binary, "--version").Trim(), ["driver"] = driver, ["driver_version"] = Command(driver, "--version").Trim(), ["headed"] = Environment.GetEnvironmentVariable("HEADED") is not null },
    ["machine_at_start"] = Machine(),
};
WriteMeta();
if (((JsonArray)meta["machine_at_start"]!["active_test_browsers"]!).Count > 0)
{
    Console.Error.WriteLine($"test browsers not started by this runner are active (see {Beside(".meta.json")}); --busy runs anyway:");
    foreach (var browser in (JsonArray)meta["machine_at_start"]!["active_test_browsers"]!) Console.Error.WriteLine($"    {browser!["pid"]} {browser["cpu_percent"]}% cpu, {browser["age_s"]} s old: {Shorten((string)browser["command"]!, 160)}");
    if (!busy) return 1;
}

// Tests run from a copy built for this run, so the projects can be rebuilt while it runs.
var binaries = Path.Combine(Path.GetTempPath(), "bidi-benchmark", run);
(string Library, string Project, string Assembly)[] projects =
[
    ("Selenium", "Selenium/Selenium.csproj", "Selenium.dll"),
    ("Playwright", "Playwright/Playwright.csproj", "Playwright.dll"),
    ("Dramaturge", "Dramaturge/DramaturgeExamples.csproj", "DramaturgeExamples.dll"),
];
foreach (var (library, project, _) in projects)
{
    if (Dotnet($"build {project} -v q -nologo -o \"{Path.Combine(binaries, library)}\"", null).ExitCode != 0)
    {
        Console.Error.WriteLine($"{library}: build failed");
        return 1;
    }
}
string Assembly(string library) => Path.Combine(binaries, library, projects.Single(project => project.Library == library).Assembly);

// Dramaturge launches the browser itself by default and through chromedriver on request, so its own BiDi mapper can be told apart from chromedriver's.
var runners = new List<(string Key, string Library, string Launch, Dictionary<string, string> Environment)>
{
    ("Selenium", "Selenium", grid is null && latencies.Length == 0 ? browserName == "firefox" ? "geckodriver" : "chromedriver" : "grid", []),
    ("Playwright", "Playwright", grid is null && latencies.Length == 0 ? "pipe" : "grid", []),
    ("Dramaturge", "Dramaturge", grid is null && latencies.Length == 0 ? "websocket" : "grid", []),
};
if (browserName == "chrome" && grid is null && latencies.Length == 0) runners.Add(("Dramaturge-cd", "Dramaturge", "chromedriver", new() { ["BENCHMARK_DRAMATURGE_LAUNCH"] = "chromedriver" }));
// Selenium loads in the session's default user context, Playwright and Dramaturge in a new one; Selenium-uc is Selenium in a new one.
if (browserName == "chrome" && grid is null && latencies.Length == 0) runners.Insert(1, ("Selenium-uc", "Selenium", "chromedriver", new() { ["BENCHMARK_SELENIUM_USER_CONTEXT"] = "new" }));
if (browserName == "firefox" && (grid is not null || latencies.Length > 0)) runners.RemoveAll(runner => runner.Library == "Playwright");
if (only is not null) runners.RemoveAll(runner => !only.Contains(runner.Key));

var servers = new List<Process>();
using var http = new HttpClient();
ControlLog.Path = Beside(".server.tsv");
using var controlPage = ServeControlPage();
var failed = 0;
var attempted = new Dictionary<(string Key, string Test, string Site, string Latency), int>();
var invocations = new JsonArray();
var roundChecks = new JsonArray();
try
{
    var toxics = new List<string>();
    var environment = new Dictionary<string, string>
    {
        ["BENCHMARK"] = file,
        ["BENCHMARK_RUN"] = run,
        ["BENCHMARK_LAUNCHES"] = Beside(".launches.jsonl"),
        ["DRAMATURGE_SKIP_DOWNLOAD"] = "true",
    };
    if (browserName == "firefox")
    {
        environment["BROWSER"] = "firefox";
        environment["BENCHMARK_FIREFOX"] = binary;
        environment["BENCHMARK_GECKODRIVER"] = driver;
    }
    else
    {
        environment["BENCHMARK_CHROME"] = binary;
        environment["BENCHMARK_CHROMEDRIVER"] = driver;
        environment["CHROMEDRIVER_EXECUTABLE"] = driver;
    }
    if (latencies.Length > 0)
    {
        var (toxiproxyPort, proxyPort, gridPort) = (FreePort(), FreePort(), FreePort());
        grid = $"http://127.0.0.1:{proxyPort}";
        toxics.Add($"http://127.0.0.1:{toxiproxyPort}/proxies/grid/toxics");
        var log = new StreamWriter(Beside(".servers.log")) { AutoFlush = true };
        // Enough slots that sessions the grid fails to delete (it leaks Playwright's until their 300 s timeout) cannot block a load.
        File.WriteAllText(Beside(".grid.toml"), $"""
            [node]
            detect-drivers = false
            max-sessions = 100
            override-max-sessions = true

            [[node.driver-configuration]]
            display-name = "{browserName}"
            max-sessions = 100
            webdriver-executable = "{driver}"
            stereotype = '{new JsonObject { ["browserName"] = browserName, [browserName == "firefox" ? "moz:firefoxOptions" : "goog:chromeOptions"] = new JsonObject { ["binary"] = binary } }.ToJsonString()}'
            """);
        Serve("toxiproxy-server", $"-host 127.0.0.1 -port {toxiproxyPort}", log);
        // The grid builds each session's WebSocket URLs from --grid-url, so BiDi and CDP traffic goes through the proxy too.
        var gridProcess = Serve("java", $"-jar \"{jar}\" standalone --host 127.0.0.1 --port {gridPort} --grid-url {grid} --config \"{Beside(".grid.toml")}\"", log);
        environment["BENCHMARK_GRID_PID"] = gridProcess.Id.ToString(CultureInfo.InvariantCulture);
        if (!await Answers($"http://127.0.0.1:{toxiproxyPort}/version", "") ||
            !(await http.PostAsync($"http://127.0.0.1:{toxiproxyPort}/proxies", Json(new JsonObject { ["name"] = "grid", ["listen"] = $"127.0.0.1:{proxyPort}", ["upstream"] = $"127.0.0.1:{gridPort}" }))).IsSuccessStatusCode ||
            !await Answers($"{grid}/status", "\"ready\": true"))
        {
            Console.Error.WriteLine($"Toxiproxy or the grid did not start: see {Beside(".servers.log")}");
            return 1;
        }
        var node = JsonNode.Parse(await http.GetStringAsync($"{grid}/status"))!["value"]!["nodes"]![0]!;
        meta["grid"] = new JsonObject { ["version"] = (string?)node["version"], ["slots"] = node["slots"]!.AsArray().Count, ["config"] = File.ReadAllText(Beside(".grid.toml")) };
        meta["toxiproxy"] = Command("toxiproxy-server", "--version").Trim();
        Console.WriteLine($"Selenium Grid {node["version"]} with {node["slots"]!.AsArray().Count} slots on port {gridPort} behind Toxiproxy on port {proxyPort}");

        // Playwright's own remote server, beside the browser like the grid, so it matches routes and continues the rest without crossing the latency.
        if (only is null || only.Contains("Playwright-server"))
        {
            var (serverPort, serverProxyPort) = (FreePort(), FreePort());
            var driverDirectory = Path.Combine(binaries, "Playwright", ".playwright");
            var nodeBinary = Directory.GetFiles(Path.Combine(driverDirectory, "node"), OperatingSystem.IsWindows() ? "node.exe" : "node", SearchOption.AllDirectories).Single();
            var serverProcess = Serve(nodeBinary, $"\"{Path.Combine(driverDirectory, "package", "cli.js")}\" run-server --host 127.0.0.1 --port {serverPort} --unsafe", log);
            if (!(await http.PostAsync($"http://127.0.0.1:{toxiproxyPort}/proxies", Json(new JsonObject { ["name"] = "playwright", ["listen"] = $"127.0.0.1:{serverProxyPort}", ["upstream"] = $"127.0.0.1:{serverPort}" }))).IsSuccessStatusCode ||
                !await Listens(serverPort))
            {
                Console.Error.WriteLine($"Playwright's server did not start: see {Beside(".servers.log")}");
                return 1;
            }
            toxics.Add($"http://127.0.0.1:{toxiproxyPort}/proxies/playwright/toxics");
            runners.Add(("Playwright-server", "Playwright", "server", new()
            {
                ["BENCHMARK_PLAYWRIGHT_SERVER"] = $"ws://127.0.0.1:{serverProxyPort}/",
                ["BENCHMARK_PLAYWRIGHT_SERVER_PID"] = serverProcess.Id.ToString(CultureInfo.InvariantCulture),
            }));
            meta["playwright_server"] = new JsonObject { ["port"] = serverPort, ["proxy_port"] = serverProxyPort };
            Console.WriteLine($"Playwright's server on port {serverPort} behind Toxiproxy on port {serverProxyPort}");
        }
    }
    else if (grid is not null)
    {
        meta["grid"] = new JsonObject { ["url"] = grid, ["note"] = "started separately: its browser binary is whatever it was configured with, recorded only in the launch records" };
    }
    WriteMeta();

    if (grid is not null) environment["SELENIUM_REMOTE_URL"] = grid;
    Console.WriteLine($"run {run}: {(firstRound == 1 ? $"{rounds} rounds" : $"rounds {firstRound} to {lastRound}")}, filter {filter}, {(grid is null ? "local browsers" : $"grid {new Uri(grid).Authority}")}, {(browserName == "firefox" ? "Firefox" : "Chrome for Testing")} {browserVersion}, rows to {file}");
    var runClock = Stopwatch.StartNew();
    for (var round = firstRound; round <= lastRound; round++)
    {
        var roundClock = Stopwatch.StartNew();
        environment["BENCHMARK_ROUND"] = round.ToString(CultureInfo.InvariantCulture);
        var check = Machine();
        check["round"] = round;
        roundChecks.Add((JsonNode)check);
        var active = (JsonArray)check["active_test_browsers"]!;
        Console.WriteLine($"round {round}/{lastRound}: load average {check["load_average"]}{(active.Count > 0 ? $", {active.Count} active test browsers not started by this runner" : "")}");
        for (var latencyIndex = 0; latencyIndex < Math.Max(1, latencies.Length); latencyIndex++)
        {
            var at = "";
            if (latencies.Length > 0)
            {
                var ms = latencies[latencyIndex];
                foreach (var proxy in toxics)
                {
                    foreach (var stream in new[] { "upstream", "downstream" }) await http.DeleteAsync($"{proxy}/{stream}");
                    // Half the round trip each way, as a real distance would add it.
                    foreach (var (stream, half) in new[] { ("upstream", ms / 2), ("downstream", ms - ms / 2) }.Where(toxic => toxic.Item2 > 0))
                    {
                        (await http.PostAsync(proxy, Json(new JsonObject { ["name"] = stream, ["type"] = "latency", ["stream"] = stream, ["attributes"] = new JsonObject { ["latency"] = half } }))).EnsureSuccessStatusCode();
                    }
                }
                environment["BENCHMARK_LATENCY_MS"] = ms.ToString(CultureInfo.InvariantCulture);
                at = $"{ms,3} ms ";
                var trips = new List<double>();
                for (var i = 0; i < 5; i++)
                {
                    var trip = Stopwatch.StartNew();
                    await http.GetStringAsync($"{grid}/status");
                    trips.Add(trip.Elapsed.TotalMilliseconds);
                }
                Console.WriteLine($"round {round}/{lastRound} {at}a status request to the grid takes {Median(trips):F0} ms");
            }

            // A seeded shuffle for each round and latency, so no library always follows the same one; MSTest shuffles each process's tests too.
            var shuffle = new Random(round * 100 + latencyIndex);
            var order = runners.OrderBy(_ => shuffle.Next()).ToList();
            foreach (var runner in order)
            {
                var seed = round * 100 + latencyIndex * 10 + runners.IndexOf(runner) + 1;
                var trx = $"{run}-r{round}-{(latencies.Length > 0 ? $"{latencies[latencyIndex]}ms-" : "")}{runner.Key}.trx";
                var clock = Stopwatch.StartNew();
                var (exitCode, output) = Dotnet(
                    $"test \"{Assembly(runner.Library)}\" --filter \"{filter}\" --logger \"trx;LogFileName={trx}\" --results-directory \"{Beside(".trx")}\" -- MSTest.RandomizeTestOrder=true MSTest.RandomTestOrderSeed={seed}",
                    new(environment.Concat(runner.Environment)));
                var summary = output.Split('\n').LastOrDefault(line => line.Contains("Total") || line.Contains("No test matches"))?.Trim() ?? "no summary";
                Console.WriteLine($"round {round}/{lastRound} {at}{runner.Key,-13} {clock.Elapsed.TotalSeconds,5:F1} s  {summary}");
                var results = ReadTrx(Path.Combine(Beside(".trx"), trx));
                invocations.Add((JsonNode)new JsonObject { ["round"] = round, ["latency_ms"] = latencies.Length > 0 ? latencies[latencyIndex] : null, ["runner"] = runner.Key, ["seed"] = seed, ["seconds"] = Math.Round(clock.Elapsed.TotalSeconds, 1), ["exit_code"] = exitCode, ["tests"] = results.Count, ["summary"] = summary });
                foreach (var result in results)
                {
                    var cell = (runner.Key, result.Test, result.Site, latencies.Length > 0 ? latencies[latencyIndex].ToString(CultureInfo.InvariantCulture) : "");
                    attempted[cell] = attempted.GetValueOrDefault(cell) + 1;
                    if (result.Outcome is "Passed" or "NotExecuted") continue;
                    failed++;
                    AppendFailure(runner, result, round, cell.Item4);
                    Console.WriteLine($"    {result.Outcome} {result.Test} {result.Site}: {Shorten(result.Message, 300)}");
                }
                if (results.Count == 0 && exitCode != 0)
                {
                    foreach (var line in output.Split('\n').Where(line => line.Contains("rror") || line.Contains("Exception")).Take(10)) Console.WriteLine("    " + line.Trim());
                }
            }
        }
        Console.WriteLine($"round {round}/{lastRound} took {roundClock.Elapsed.TotalSeconds:F1} s");
    }
    Console.WriteLine($"run took {runClock.Elapsed.TotalSeconds:F1} s");
    meta["run_seconds"] = Math.Round(runClock.Elapsed.TotalSeconds, 1);
    Console.WriteLine();
}
finally
{
    foreach (var server in servers) server.Kill(entireProcessTree: true);
    try
    {
        Directory.Delete(binaries, recursive: true);
    }
    catch (IOException)
    {
    }
    meta["invocations"] = invocations;
    meta["machine_by_round"] = roundChecks;
    meta["machine_at_end"] = Machine();
    meta["launches"] = Launches();
    meta["warm_up_ms_total"] = File.Exists(Beside(".launches.jsonl"))
        ? File.ReadLines(Beside(".launches.jsonl")).Sum(line => (double)JsonNode.Parse(line)!["warm_up_ms"]!) : 0;
    if (File.Exists(Beside(".servers.log")))
    {
        var lines = File.ReadAllLines(Beside(".servers.log"));
        meta["grid_sessions_not_deleted"] = lines.Select(line => Regex.Match(line, @"Failed to execute request \(DELETE \S+/session/(\w+)\)")).Where(match => match.Success).Select(match => match.Groups[1].Value).Distinct().Count();
        meta["grid_session_timeouts"] = lines.Count(line => line.Contains("timed out", StringComparison.OrdinalIgnoreCase));
    }
    meta["failed_loads"] = failed;
    WriteMeta();
}

Console.WriteLine($"machine: load average {meta["machine_at_start"]!["load_average"]} at the start, {meta["machine_at_end"]!["load_average"]} at the end; " +
    $"test browsers not started by this runner: {((JsonArray)meta["machine_at_start"]!["test_browsers"]!).Count} at the start ({((JsonArray)meta["machine_at_start"]!["active_test_browsers"]!).Count} active), " +
    $"{((JsonArray)meta["machine_at_end"]!["test_browsers"]!).Count} at the end ({((JsonArray)meta["machine_at_end"]!["active_test_browsers"]!).Count} active)");
Console.WriteLine($"warm-up loads: {meta["warm_up_ms_total"]} ms in all; failed loads: {failed}" +
    (meta["grid_sessions_not_deleted"] is { } leaked ? $"; grid sessions the grid failed to delete: {leaked}" : ""));
Console.WriteLine($"metadata in {Beside(".meta.json")}");
foreach (var launch in (JsonArray)meta["launches"]!) Console.WriteLine($"page settings: {launch!["library"]} {launch["launch"]} {launch["user_context"]} user context: {launch["page"]}");
foreach (var launch in (JsonArray)meta["launches"]!) Console.WriteLine($"launch: {launch!["library"]} {launch["launch"]} {launch["user_context"]}: {Shorten(string.Join(" <- ", ((JsonArray)launch["processes"]!).Select(process => Path.GetFileName(((string)process!["command"]!).Split(" --")[0]))), 200)}");
Console.WriteLine();

var rows = File.Exists(file) ? ReadRows(file).ToList() : [];
var expected = attempted.Keys.GroupBy(cell => (cell.Key, cell.Test, cell.Site, cell.Latency)).ToDictionary(group => group.Key, _ => rounds);
PrintTables(rows, perRun: false, expected);
if (File.Exists(Beside(".requests.tsv"))) PrintRequestDifferences(ReadRequests(Beside(".requests.tsv")).ToList(), rows);
if (File.Exists(Beside(".requests.tsv")) && File.Exists(Beside(".server.tsv"))) PrintKinds([Beside(".requests.tsv")], [Beside(".server.tsv")], rows);
return failed > 0 ? 1 : 0;

void WriteMeta() => File.WriteAllText(Beside(".meta.json"), meta.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

// The first launch record of each library and launch, with the browser's and driver's command lines.
JsonArray Launches()
{
    if (!File.Exists(Beside(".launches.jsonl"))) return [];
    var records = File.ReadLines(Beside(".launches.jsonl")).Select(line => JsonNode.Parse(line)!.AsObject()).ToList();
    return [.. records.GroupBy(record => ((string)record["library"]!, (string)record["launch"]!, (string?)record["user_context"])).Select(group =>
    {
        var first = (JsonObject)group.First().DeepClone();
        first["processes_launched"] = group.Count();
        first["warm_up_errors"] = group.Count(record => record["error"] is not null);
        return (JsonNode)first;
    })];
}

void AppendFailure((string Key, string Library, string Launch, Dictionary<string, string> Environment) runner, TrxResult result, int round, string latency)
{
    var header = File.Exists(file) ? File.ReadLines(file).First() : Header;
    if (!File.Exists(file)) File.AppendAllText(file, Header + "\n");
    var load = Guid.NewGuid().ToString("N")[..8];
    var values = new Dictionary<string, string>
    {
        ["run"] = run, ["load"] = load, ["time"] = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        ["library"] = runner.Library, ["browser"] = browserName == "firefox" ? "firefox" : runner.Library == "Playwright" ? "chromium" : "chrome", ["test"] = result.Test, ["site"] = result.Site,
        ["grid"] = grid is null ? "" : new Uri(grid).Authority, ["latency_ms"] = latency, ["launch"] = runner.Launch, ["browser_binary"] = runner.Library == "Playwright" && browserName == "firefox" ? "" : binary,
        ["round"] = round.ToString(CultureInfo.InvariantCulture), ["outcome"] = "failed",
        ["user_context"] = runner.Environment.GetValueOrDefault("BENCHMARK_SELENIUM_USER_CONTEXT", runner.Library == "Selenium" ? "default" : "new"),
    };
    File.AppendAllText(file, string.Join('\t', header.Split('\t').Select(column => values.GetValueOrDefault(column, ""))) + "\n");
    var errors = Beside(".errors.tsv");
    if (!File.Exists(errors)) File.AppendAllText(errors, ErrorsHeader + "\n");
    File.AppendAllText(errors, string.Join('\t', run, load, runner.Library, result.Test, result.Site, $"{result.Outcome}: {result.Message}".ReplaceLineEndings(" / ").Replace('\t', ' ')) + "\n");
}

static List<TrxResult> ReadTrx(string path)
{
    if (!File.Exists(path)) return [];
    XNamespace ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
    var document = XDocument.Load(path);
    var classes = document.Descendants(ns + "UnitTest").ToDictionary(test => (string)test.Attribute("id")!, test => ((string)test.Element(ns + "TestMethod")!.Attribute("className")!).Split('.').Last());
    return [.. document.Descendants(ns + "UnitTestResult").Select(result =>
    {
        var name = (string)result.Attribute("testName")!;
        var method = name.Split(' ', 2)[0];
        var arguments = Regex.Matches(name, "\"((?:[^\"\\\\]|\\\\.)*)\"").Select(match => match.Groups[1].Value).ToList();
        var test = $"{classes[(string)result.Attribute("testId")!]}.{method}{(arguments.Count > 1 ? $"({arguments[1]})" : "")}";
        var message = string.Join(" / ", result.Descendants(ns + "Message").Select(element => element.Value.Trim()));
        return new TrxResult(test, arguments.FirstOrDefault() ?? "", (string)result.Attribute("outcome")!, message);
    })];
}

// Load average, and drivers, grids, proxies and test browsers this runner did not start. A test browser is a browser started with
// automation flags or from a test build; it counts as active when its processes use 5% CPU or more, or it is under 10 minutes old,
// so idle browsers left over from old runs are recorded but do not stop a run.
JsonObject Machine()
{
    var processes = Command("ps", "-axww -o pid=,ppid=,pcpu=,etime=,command=").Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Trim().Split(' ', 5, StringSplitOptions.RemoveEmptyEntries)).Where(parts => parts.Length == 5)
        .Select(parts => (Pid: int.Parse(parts[0]), Parent: int.Parse(parts[1]), Cpu: double.Parse(parts[2], CultureInfo.InvariantCulture), Age: Seconds(parts[3]), Command: parts[4])).ToList();
    var ours = Below(Environment.ProcessId);
    var others = processes.Where(process => !ours.Contains(process.Pid)).ToList();
    var browsers = others.Where(process => (!process.Command.Contains("--type=") && Regex.IsMatch(process.Command.Split(" --")[0], @"/(Google Chrome( for Testing)?|Chromium|chrome|chrome-headless-shell|headless_shell|Microsoft Edge)$")
        && (process.Command.Contains("--enable-automation") || process.Command.Contains("--remote-debugging") || process.Command.Contains("--test-type=webdriver")
            || Regex.IsMatch(process.Command, "Chrome for Testing|ms-playwright|chrome-headless-shell|Chromium.app")))
        || (!process.Command.Contains("-contentproc") && Regex.IsMatch(process.Command.Split(" -")[0], @"/firefox(-bin)?$")
            && Regex.IsMatch(process.Command, "-marionette|--remote-debugging-port|-juggler|ms-playwright|rust_mozprofile")))
        .Select(process =>
        {
            var tree = Below(process.Pid);
            return (process.Pid, Cpu: processes.Where(child => tree.Contains(child.Pid)).Sum(child => child.Cpu), process.Age, process.Command);
        }).ToList();
    JsonNode Describe((int Pid, double Cpu, double Age, string Command) process) =>
        new JsonObject { ["pid"] = process.Pid, ["cpu_percent"] = Math.Round(process.Cpu, 1), ["age_s"] = Math.Round(process.Age), ["command"] = Shorten(process.Command, 400) };
    return new JsonObject
    {
        ["time"] = DateTimeOffset.UtcNow.ToString("O"),
        ["load_average"] = LoadAverage(),
        ["cpu_times"] = CpuTimes(),
        ["drivers_grids_proxies"] = new JsonArray([.. others.Where(process => Regex.IsMatch(process.Command.Split(' ')[0], @"(chromedriver|toxiproxy-server|geckodriver|msedgedriver|java)$")
            && Regex.IsMatch(process.Command, @"chromedriver|selenium-server|toxiproxy-server|geckodriver|msedgedriver"))
            .Select(process => Describe((process.Pid, process.Cpu, process.Age, process.Command)))]),
        ["test_browsers"] = new JsonArray([.. browsers.Select(Describe)]),
        ["active_test_browsers"] = new JsonArray([.. browsers.Where(browser => browser.Cpu >= 5.0 || browser.Age < 600).Select(Describe)]),
    };

    HashSet<int> Below(int root)
    {
        var below = new HashSet<int> { root };
        for (var added = true; added;)
        {
            added = false;
            foreach (var process in processes.Where(process => below.Contains(process.Parent) && below.Add(process.Pid))) added = true;
        }
        return below;
    }

    static double Seconds(string elapsed)
    {
        var days = elapsed.Split('-');
        var clock = days[^1].Split(':').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).Reverse().ToArray();
        return (days.Length == 2 ? double.Parse(days[0], CultureInfo.InvariantCulture) * 86400 : 0) + clock[0] + (clock.Length > 1 ? clock[1] * 60 : 0) + (clock.Length > 2 ? clock[2] * 3600 : 0);
    }
}

static string PackageVersion(string project, string package) =>
    XDocument.Load(project).Descendants("PackageReference").FirstOrDefault(reference => (string?)reference.Attribute("Include") == package)?.Attribute("Version")?.Value ?? "";

static JsonObject MachineFacts()
{
    if (!OperatingSystem.IsLinux())
    {
        return new JsonObject
        {
            ["name"] = Environment.MachineName,
            ["model"] = Command("sysctl", "-n hw.model").Trim(),
            ["cpu"] = Command("sysctl", "-n machdep.cpu.brand_string").Trim(),
            ["cores"] = Environment.ProcessorCount,
            ["memory_bytes"] = Command("sysctl", "-n hw.memsize").Trim(),
            ["os"] = $"{RuntimeInformation.OSDescription} (macOS {Command("sw_vers", "-productVersion").Trim()})",
        };
    }
    return new JsonObject
    {
        ["name"] = Environment.MachineName,
        ["model"] = $"{Read("/sys/devices/virtual/dmi/id/sys_vendor")} {Read("/sys/devices/virtual/dmi/id/product_name")}".Trim(),
        ["cpu"] = Value("/proc/cpuinfo", "model name"),
        ["cores"] = Environment.ProcessorCount,
        ["memory_bytes"] = long.TryParse(Value("/proc/meminfo", "MemTotal").Split(' ')[0], out var kilobytes) ? (kilobytes * 1024).ToString(CultureInfo.InvariantCulture) : "",
        ["os"] = $"{RuntimeInformation.OSDescription} ({Value("/etc/os-release", "PRETTY_NAME")})",
        // 1 stops Chrome's namespace sandbox unless an AppArmor profile allows the binary; the workflow sets it to 0 rather than pass --no-sandbox.
        ["apparmor_restrict_unprivileged_userns"] = Read("/proc/sys/kernel/apparmor_restrict_unprivileged_userns"),
    };

    static string Read(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : "";

    static string Value(string path, string key) => File.Exists(path)
        ? File.ReadLines(path).Where(line => line.StartsWith(key, StringComparison.Ordinal)).Select(line => line[(line.IndexOfAny([':', '=']) + 1)..].Trim().Trim('"')).FirstOrDefault() ?? ""
        : "";
}

static string LoadAverage() => OperatingSystem.IsLinux()
    ? string.Join(' ', File.ReadAllText("/proc/loadavg").Split(' ').Take(3))
    : Command("sysctl", "-n vm.loadavg").Trim().Trim('{', '}').Trim();

// Linux only, cumulative since boot: the difference between two records is each state's share of the time between them, steal (a VM's time taken by its host) included.
static JsonObject? CpuTimes() => OperatingSystem.IsLinux()
    ? new JsonObject(new[] { "user", "nice", "system", "idle", "iowait", "irq", "softirq", "steal" }
        .Zip(File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1), (name, value) => KeyValuePair.Create(name, (JsonNode?)long.Parse(value, CultureInfo.InvariantCulture))))
    : null;

static JsonObject? HostedRunner() => Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true" ? null : new JsonObject(new[]
{
    "GITHUB_REPOSITORY", "GITHUB_WORKFLOW", "GITHUB_EVENT_NAME", "GITHUB_REF", "GITHUB_SHA", "GITHUB_RUN_ID", "GITHUB_RUN_NUMBER", "GITHUB_RUN_ATTEMPT", "GITHUB_JOB",
    "BENCHMARK_EXPERIMENT", "RUNNER_NAME", "RUNNER_ENVIRONMENT", "RUNNER_OS", "RUNNER_ARCH", "ImageOS", "ImageVersion",
}.Select(name => KeyValuePair.Create(name, (JsonNode?)Environment.GetEnvironmentVariable(name))));

static string Command(string command, string arguments)
{
    try
    {
        using var process = Process.Start(new ProcessStartInfo(command, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output + error.Result;
    }
    catch (System.ComponentModel.Win32Exception exception)
    {
        return exception.Message;
    }
}

static string Shorten(string text, int length) => text.Length > length ? text[..(length - 3)] + "..." : text;

HttpListener ServeControlPage()
{
    var listener = new HttpListener();
    listener.Prefixes.Add($"http://127.0.0.1:{controlPort}/");
    listener.Prefixes.Add($"http://localhost:{controlPort}/");
    try
    {
        listener.Start();
    }
    catch (HttpListenerException exception)
    {
        Console.Error.WriteLine($"control page not served, port {controlPort}: {exception.Message}");
        Environment.Exit(1);
    }
    _ = Task.Run(async () =>
    {
        while (listener.IsListening)
        {
            try
            {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => context.Request.Url!.AbsolutePath.StartsWith("/control/kinds") ? AnswerKindsAsync(context) : Task.Run(() => AnswerControlPage(context)));
            }
            catch (Exception) when (!listener.IsListening)
            {
            }
        }
    });
    return listener;
}

// /control/burst/{n}: n scripts in the document. /control/chain/{n}: n scripts, each adding the next. /control/waves/{d}/{w}: w scripts in
// the document, and when all w of a wave have run, the last adds the next wave's w, d waves in all. ?data={k} adds k data: URL images.
// /control/abort: a script starts a fetch and aborts it 100 ms later. /control/pending: a fetch starts after the load event.
// /control/bodies/{n}/{b}: n scripts whose bodies are b bytes, "//" and the script's number in six digits, then x and a newline.
// ?match={m} on a burst asks for its first m scripts from localhost instead of 127.0.0.1, and a script sent with an X-Benchmark header
// records the host it was sent to in window.benchmarkHeaders.
// /control/kinds redirects to a document whose requests are one of each kind, each URL /control/kinds/{token}/{kind} with a token
// for the load, and the runner writes every request it receives to the run's .server.tsv. The gate iframe holds the load event until
// the requests the page's scripts start have arrived, or 5 s.
static async Task AnswerKindsAsync(HttpListenerContext context)
{
    var request = context.Request;
    var response = context.Response;
    var path = request.Url!.AbsolutePath.Trim('/').Split('/');
    // A token starting with r marks a load of /control/kinds?read, whose scripts read every fetch's body.
    var token = path.Length > 2 ? path[2] : (request.Url.Query.Contains("read") ? "r" : "") + Guid.NewGuid().ToString("N")[..10];
    var read = token.StartsWith('r') ? ".then(response => response.text())" : "";
    var kind = path.Length > 3 ? path[3] : "start";
    if (kind == "cors" && request.HttpMethod == "OPTIONS") kind = "cors-preflight";
    ControlLog.Write(token, kind, request.HttpMethod, request.Url.ToString());
    var other = $"http://localhost:{request.Url.Port}";
    var at = $"/control/kinds/{token}";
    response.Headers["Cache-Control"] = "no-store";
    if (kind == "websocket" && request.IsWebSocketRequest)
    {
        var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
        await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
        return;
    }
    if (kind is "start" or "redirect")
    {
        response.StatusCode = 302;
        response.RedirectLocation = kind == "start" ? $"{at}/document" : $"{at}/redirected";
        response.Close();
        return;
    }
    if (kind == "gate")
    {
        for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(5) && !ControlLog.Arrived(token, KindsStarted()); ) await Task.Delay(10);
    }
    if (kind is "cors" or "cors-preflight")
    {
        response.Headers["Access-Control-Allow-Origin"] = request.Headers["Origin"] ?? "*";
        response.Headers["Access-Control-Allow-Headers"] = "X-Kind";
    }
    var (status, type, body) = kind switch
    {
        "document" => (200, "text/html",
            "<!doctype html><html><head><meta charset=\"utf-8\"><script>performance.setResourceTimingBufferSize(100000)</script><title>kinds</title>" +
            $"<link rel=\"icon\" href=\"{at}/favicon\"><link rel=\"stylesheet\" href=\"{at}/stylesheet\"><script src=\"{at}/script\"></script></head>" +
            $"<body>kinds<img src=\"{at}/image\"><img src=\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg'/%3E\"><iframe src=\"{at}/iframe\"></iframe><iframe src=\"{at}/gate\"></iframe></body></html>"),
        "stylesheet" => (200, "text/css", $"@font-face {{ font-family: kind; src: url({at}/font); }} body {{ font-family: kind; }}"),
        "script" => (200, "text/javascript",
            $"fetch('{at}/fetch'){read}; const xhr = new XMLHttpRequest(); xhr.open('GET', '{at}/xhr'); xhr.send(); fetch('{at}/post', {{ method: 'POST', body: 'x' }}){read}; " +
            $"fetch('{other}{at}/cors', {{ headers: {{ 'X-Kind': 'cors' }} }}){read}; navigator.sendBeacon('{at}/beacon', 'x'); new Worker('{at}/worker'); " +
            $"new WebSocket('ws://127.0.0.1:{request.Url.Port}{at}/websocket'); fetch('{at}/missing'){read}; fetch('{at}/redirect'){read};"),
        "worker" => (200, "text/javascript", $"fetch('{at}/worker-fetch'){read};"),
        "iframe" => (200, "text/html", $"<!doctype html><img src=\"{at}/iframe-image\">"),
        "image" or "iframe-image" or "favicon" => (200, "image/svg+xml", "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"),
        "missing" => (404, "text/plain", ""),
        "cors-preflight" => (204, "", ""),
        _ => (200, "text/plain", kind),
    };
    response.StatusCode = status;
    if (type != "") response.ContentType = type;
    var bytes = Encoding.UTF8.GetBytes(body);
    response.ContentLength64 = bytes.Length;
    response.OutputStream.Write(bytes);
    response.Close();
}

static string[] KindsStarted() => ["fetch", "xhr", "post", "cors", "beacon", "worker-fetch", "websocket", "missing", "redirected", "font", "iframe-image"];

static void AnswerControlPage(HttpListenerContext context)
{
    var path = context.Request.Url!.AbsolutePath.Trim('/').Split('/');
    var dataUrls = int.TryParse(context.Request.QueryString["data"], out var k) ? k : 0;
    var matched = int.TryParse(context.Request.QueryString["match"], out var m) ? m : 0;
    var marked = context.Request.Headers["X-Benchmark"] is null ? "" : $"(window.benchmarkHeaders ??= []).push('{context.Request.Url.Authority}');";
    var (type, body) = path switch
    {
        ["control", "burst", var n] when int.TryParse(n, out var count) =>
            ("text/html", Document($"burst {count}", string.Concat(Enumerable.Range(1, count).Select(i => $"<script src=\"{(i <= matched ? $"http://localhost:{context.Request.Url.Port}" : "")}/control/burst/{count}/{i}.js\"></script>")))),
        ["control", "chain", var n] when int.TryParse(n, out var count) =>
            ("text/html", Document($"chain {count}", count > 0 ? $"<script src=\"/control/chain/{count}/1.js\"></script>" : "")),
        ["control", "waves", var d, var w] when int.TryParse(d, out var depth) && int.TryParse(w, out var width) =>
            ("text/html", Document($"waves {depth} x {width}", string.Concat(Enumerable.Range(1, width).Select(i => $"<script src=\"/control/waves/{depth}/{width}/1-{i}.js\"></script>")))),
        ["control", "waves", var d, var w, var name] when int.TryParse(d, out var depth) && int.TryParse(w, out var width) && int.TryParse(name.Split('-')[0], out var wave) =>
            ("text/javascript", wave >= depth ? "" :
                $"(window.benchmarkWaves ??= {{}})[{wave}] = (window.benchmarkWaves[{wave}] ?? 0) + 1; if (window.benchmarkWaves[{wave}] === {width}) for (let i = 1; i <= {width}; i++) " +
                $"document.head.append(Object.assign(document.createElement('script'), {{ src: '/control/waves/{depth}/{width}/{wave + 1}-' + i + '.js' }}));"),
        ["control", "burst", _, var name] when name.EndsWith(".js") => ("text/javascript", marked),
        ["control", "abort"] => ("text/html", Document("abort",
            "<script>const controller = new AbortController(); fetch('/control/abort/fetch', { signal: controller.signal }).catch(() => {}); setTimeout(() => controller.abort(), 100);</script>")),
        ["control", "pending"] => ("text/html", Document("pending", "<script>addEventListener('load', () => setTimeout(() => fetch('/control/pending/slow').catch(() => {}), 0));</script>")),
        ["control", "abort" or "pending", _] => ("text/plain", "x"),
        ["control", "bodies", var n, var b] when int.TryParse(n, out var count) && int.TryParse(b, out var size) && size > 9 =>
            ("text/html", Document($"bodies {count} x {size}", string.Concat(Enumerable.Range(1, count).Select(i => $"<script src=\"/control/bodies/{count}/{size}/{i}.js\"></script>")))),
        ["control", "bodies", _, var b, var name] when int.TryParse(b, out var size) && size > 9 && int.TryParse(name.Replace(".js", ""), out var i) =>
            ("text/javascript", $"//{i:D6}" + new string('x', size - 9) + "\n"),
        ["control", "chain", var n, var name] when int.TryParse(n, out var count) && int.TryParse(name.Replace(".js", ""), out var i) =>
            ("text/javascript", i < count ? $"document.head.append(Object.assign(document.createElement('script'), {{ src: '/control/chain/{count}/{i + 1}.js' }}));" : ""),
        _ => ("", ""),
    };
    var response = context.Response;
    response.Headers["Cache-Control"] = "no-store";
    response.StatusCode = type == "" ? 404 : 200;
    if (type != "") response.ContentType = type;
    var bytes = Encoding.UTF8.GetBytes(body);
    response.ContentLength64 = bytes.Length;
    response.OutputStream.Write(bytes);
    response.Close();

    string Document(string title, string subresources) =>
        $"<!doctype html><html><head><meta charset=\"utf-8\"><script>performance.setResourceTimingBufferSize(100000)</script><title>{title}</title></head><body>{subresources}" +
        string.Concat(Enumerable.Range(1, dataUrls).Select(i => $"<img src=\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' id='d{i}'/%3E\">")) +
        "</body></html>";
}

Process Serve(string command, string arguments, StreamWriter log)
{
    var server = new Process { StartInfo = new ProcessStartInfo(command, arguments) { RedirectStandardOutput = true, RedirectStandardError = true } };
    DataReceivedEventHandler write = (_, line) => { if (line.Data is not null) lock (log) log.WriteLine(line.Data); };
    server.OutputDataReceived += write;
    server.ErrorDataReceived += write;
    server.Start();
    server.BeginOutputReadLine();
    server.BeginErrorReadLine();
    servers.Add(server);
    return server;
}

static async Task<bool> Listens(int port)
{
    for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(60); await Task.Delay(250))
    {
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port);
            return true;
        }
        catch (SocketException)
        {
        }
    }
    return false;
}

async Task<bool> Answers(string url, string containing)
{
    for (var clock = Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(60); await Task.Delay(250))
    {
        try
        {
            if ((await http.GetStringAsync(url)).Contains(containing)) return true;
        }
        catch (HttpRequestException)
        {
        }
    }
    return false;
}

static StringContent Json(JsonObject body) => new(body.ToJsonString(), Encoding.UTF8, "application/json");

static int FreePort()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return ((IPEndPoint)listener.LocalEndpoint).Port;
}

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
        yield return name => columns.TryGetValue(name, out var index) && index < fields.Length ? fields[index] : "";
    }
}

static IEnumerable<Row> ReadRows(string path) => ReadTsv(path).Select(field =>
{
    double Number(string name) => double.TryParse(field(name), CultureInfo.InvariantCulture, out var value) ? value : double.NaN;
    double Count(string name) => field("page_requests_total") == "" ? double.NaN : Number(name);
    var test = field("test").Split('.', 2);
    var key = (field("library"), field("launch"), field("user_context")) switch
    {
        ("Dramaturge", "chromedriver", _) => "Dramaturge-cd",
        ("Playwright", "server", _) => "Playwright-server",
        ("Selenium", _, "new") => "Selenium-uc",
        var (library, _, _) => library,
    };
    return new Row(field("run"), field("load"), key, test[0], test[1], field("site"),
        Number("dom_content_loaded_ms"), Number("load_ms"), Count("page_requests"), Count("requests_seen"), Count("requests_held"), Count("hold_ms"), Number("finish_ms"), field("viewport"), field("grid"), Number("latency_ms"),
        field("launch"), field("round"), Number("next_command_ms"), double.TryParse(field("handler_errors"), CultureInfo.InvariantCulture, out var errors) ? errors : 0, field("outcome") == "" ? "loaded" : field("outcome"),
        field("browser_version"), Number("page_requests_total"));
});

static IEnumerable<Request> ReadRequests(string path) => ReadTsv(path).Where(field => field("before_load") == "true").Select(field =>
    new Request(field("load"), field("library"), field("test"), field("site"), field("source"), field("url"), field("blocked")));

void PrintTables(List<Row> rows, bool perRun, Dictionary<(string Key, string Test, string Site, string Latency), int>? expected)
{
    var libraries = keys.Where(key => rows.Any(row => row.Library == key)).ToArray();
    const int width = 44;
    Console.WriteLine("viewport, innerWidth x innerHeight (rows): " + string.Join(", ", rows.Where(row => row.Outcome == "loaded").GroupBy(row => (row.Library, Viewport: row.Viewport == "" ? "not recorded" : row.Viewport))
        .Select(group => $"{group.Key.Library} {group.Key.Viewport} ({group.Count()})")));
    Console.WriteLine("browser version (rows): " + string.Join(", ", rows.Where(row => row.Outcome == "loaded").GroupBy(row => (row.Library, Version: row.BrowserVersion == "" ? "not recorded" : row.BrowserVersion))
        .Select(group => $"{group.Key.Library} {group.Key.Version} ({group.Count()})")));
    // A page's resource timing buffer holds 250 entries unless the page raises it, so a longer list was cut short.
    if (rows.Where(row => row.PageTotal >= 251).GroupBy(row => (row.Library, row.Site)).ToList() is { Count: > 0 } capped)
        Console.WriteLine("page's list at the 250-entry resource timing cap (rows): " + string.Join(", ", capped.Select(group => $"{group.Key.Library} {group.Key.Site} ({group.Count()})")));
    Console.WriteLine("browsers started (rows): " + string.Join(", ", rows.GroupBy(row => (row.Library, Where: row.Grid == "" ? $"on this machine ({(row.Launch == "" ? "launch not recorded" : row.Launch)})" : $"by the grid at {row.Grid}"))
        .Select(group => $"{group.Key.Library} {group.Key.Where} ({group.Count()})")));
    Console.WriteLine();
    foreach (var group in rows.GroupBy(row => (row.Scenario, row.Site)))
    {
        var methods = group.Select(row => Method(row.Variant)).Distinct().ToList();
        var variants = group.Select(row => row.Variant).Distinct()
            .OrderBy(variant => variant == "Baseline" ? 0 : 1).ThenBy(variant => methods.IndexOf(Method(variant))).ThenBy(variant => variant, StringComparer.Ordinal).ToList();
        // A line is one variant in one run at one latency; runs are told apart only when several are printed.
        var series = group.OrderBy(row => perRun ? row.Run : "").ThenBy(row => row.Latency).Select(Series).Distinct().ToList();
        var lines = variants.SelectMany(variant => series.Select(run => (Variant: variant, Run: run))).ToList();
        var label = lines.Max(line => $"{line.Variant} {line.Run}".Trim().Length) + 2;

        Console.WriteLine($"{group.Key.Scenario} on {group.Key.Site}");
        Console.WriteLine("loads: present / expected, then f for failed loads (the page did not load), e for loads with handler errors, and ! where libraries have unequal numbers of loads");
        Console.WriteLine("variant".PadRight(label) + string.Concat(libraries.Select(library => library.PadRight(width))));
        foreach (var (variant, run) in lines)
        {
            var cells = libraries.Select(library =>
            {
                var loads = Select(group.Key.Site, library, run, group.Key.Scenario, variant).ToList();
                var latency = loads.Select(row => row.Latency).FirstOrDefault(value => !double.IsNaN(value), double.NaN);
                var test = $"{group.Key.Scenario}.{variant}";
                var wanted = expected is null ? (int?)null : expected.GetValueOrDefault((library, test, group.Key.Site, double.IsNaN(latency) ? Regex.Match(run, @"(\d+) ms").Groups[1].Value : latency.ToString(CultureInfo.InvariantCulture)));
                var present = loads.Count(row => row.Outcome == "loaded");
                var failures = loads.Count(row => row.Outcome == "failed");
                var withErrors = loads.Count(row => row.HandlerErrors > 0);
                if (loads.Count == 0 && wanted is null or 0) return "-".PadRight(width);
                var unequal = libraries.Select(other => Select(group.Key.Site, other, run, group.Key.Scenario, variant).ToList()).Where(other => other.Count > 0)
                    .Select(other => other.Count(row => row.Outcome == "loaded")).Distinct().Count() > 1;
                return $"{(unequal ? "!" : "")}{present}{(wanted is int w ? $" / {w}" : "")}{(failures > 0 ? $" {failures}f" : "")}{(withErrors > 0 ? $" {withErrors}e" : "")}".PadRight(width);
            });
            Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
        }

        Console.WriteLine("loadEventEnd ms: median [min-max] (loads), then minus that library's LogTest.Baseline load in the same round: median [min-max] of the rounds' differences");
        PrintTimes(row => row.Load);
        if (group.Any(row => !double.IsNaN(row.Finish)))
        {
            Console.WriteLine("finish ms, from the same origin as loadEventEnd to the feature's work done (WorkTest: the last handler for a request started before the load event");
            Console.WriteLine("returned; WaitTest: the test's code has the response; MockTest: the stub's responseEnd in the page): median [min-max] (loads), then minus the same round's Baseline load as above");
            PrintTimes(row => row.Finish);
        }
        if (group.Any(row => !double.IsNaN(row.NextCommand)))
        {
            Console.WriteLine("when the test could go on: the client's clock when one command after the navigation returned, ms from the page's time origin, then minus the same round's Baseline load");
            PrintTimes(row => row.NextCommand);
        }

        var fitted = group.Select(row => row.Latency).Where(latency => latency > 0).Distinct().Count();
        if (fitted > 1)
        {
            Console.WriteLine("round trips the load waited on: each round's least-squares slope of loadEventEnd ms against round-trip latency ms over the latencies with a toxic (above 0 ms),");
            Console.WriteLine("as median [min-max] over rounds (rounds), then the median of their projections to no latency, the median of their rms residuals, and the slope between neighbouring latencies' medians");
            PrintFits(row => row.Load);
            if (group.Any(row => !double.IsNaN(row.Finish)))
            {
                Console.WriteLine("the same for finish ms");
                PrintFits(row => row.Finish);
            }
        }

        Console.WriteLine("requests started before the load event: page's list / handler's list / held / total hold ms, medians");
        foreach (var (variant, run) in lines)
        {
            var cells = libraries.Select(library =>
            {
                var loads = Select(group.Key.Site, library, run, group.Key.Scenario, variant).Where(row => row.Outcome == "loaded").ToList();
                return loads.Count == 0 || loads.Any(row => double.IsNaN(row.Page)) ? "-".PadRight(width)
                    : $"{Median(loads.Select(row => row.Page)),3:F0} / {Median(loads.Select(row => row.Seen)),3:F0} / {Median(loads.Select(row => row.Held)),3:F0} / {Median(loads.Select(row => row.HoldMs)),6:F1}".PadRight(width);
            });
            Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
        }
        Console.WriteLine();

        void PrintTimes(Func<Row, double> time)
        {
            Console.WriteLine("variant".PadRight(label) + string.Concat(libraries.Select(library => library.PadRight(width))));
            foreach (var (variant, run) in lines)
            {
                var cells = libraries.Select(library =>
                {
                    var measured = Select(group.Key.Site, library, run, group.Key.Scenario, variant).Where(row => !double.IsNaN(time(row))).ToList();
                    var loads = measured.Select(time).ToList();
                    if (loads.Count == 0) return "-".PadRight(width);
                    var baseline = Select(group.Key.Site, library, run, "LogTest", "Baseline").Where(row => !double.IsNaN(row.Load)).GroupBy(row => row.Round).ToDictionary(round => round.Key, round => Median(round.Select(row => row.Load)));
                    var differences = measured.GroupBy(row => row.Round).Where(round => baseline.ContainsKey(round.Key)).Select(round => Median(round.Select(time)) - baseline[round.Key]).ToList();
                    var difference = differences.Count == 0 ? "" : $"{Median(differences):+0;-0;0} [{differences.Min():+0;-0;0}..{differences.Max():+0;-0;0}]";
                    return $"{Median(loads),5:F0} [{loads.Min():F0}-{loads.Max():F0}] ({loads.Count}) {difference}".PadRight(width);
                });
                Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
            }
        }

        void PrintFits(Func<Row, double> time)
        {
            const int fitWidth = 60;
            Console.WriteLine("variant".PadRight(label) + string.Concat(libraries.Select(library => library.PadRight(fitWidth))));
            foreach (var variant in variants)
            {
                foreach (var run in perRun ? group.Select(row => row.Run).Distinct().Order() : new[] { "" }.Order())
                {
                    var cells = libraries.Select(library =>
                    {
                        var loads = group.Where(row => row.Library == library && row.Variant == variant && (!perRun || row.Run == run) && row.Latency > 0 && !double.IsNaN(time(row))).ToList();
                        var byRound = loads.GroupBy(row => row.Round).Select(round => (Points: round.Select(row => (X: row.Latency, Y: time(row))).ToList(), Line: Fit(round.Select(row => (row.Latency, time(row))))))
                            .Where(round => round.Line is not null).Select(round => (round.Line!.Value.Slope, round.Line.Value.Intercept,
                                Residual: Math.Sqrt(round.Points.Average(point => Math.Pow(point.Y - (round.Line.Value.Intercept + round.Line.Value.Slope * point.X), 2))))).ToList();
                        if (byRound.Count == 0) return "-".PadRight(fitWidth);
                        var slopes = byRound.Select(round => round.Slope).ToList();
                        var medians = loads.GroupBy(row => row.Latency).OrderBy(points => points.Key).Select(points => (Latency: points.Key, Median: Median(points.Select(time)))).ToList();
                        var segments = string.Join("/", medians.Zip(medians.Skip(1), (low, high) => ((high.Median - low.Median) / (high.Latency - low.Latency)).ToString("F1", CultureInfo.InvariantCulture)));
                        return $"{Median(slopes),5:F1} [{slopes.Min():F1}-{slopes.Max():F1}] ({slopes.Count}) {Median(byRound.Select(round => round.Intercept)),4:F0} ms ±{Median(byRound.Select(round => round.Residual)):F0} {segments}".PadRight(fitWidth);
                    });
                    Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
                }
            }
        }
    }

    string Series(Row row) => $"{(perRun ? row.Run : "")} {(double.IsNaN(row.Latency) ? "" : $"{row.Latency:F0} ms")}".Trim();

    IEnumerable<Row> Select(string site, string library, string series, string scenario, string variant) =>
        rows.Where(row => row.Site == site && row.Library == library && row.Scenario == scenario && row.Variant == variant && Series(row) == series);
}

static (double Slope, double Intercept)? Fit(IEnumerable<(double X, double Y)> points)
{
    var list = points.ToList();
    if (list.Select(point => point.X).Distinct().Count() < 2) return null;
    var (meanX, meanY) = (list.Average(point => point.X), list.Average(point => point.Y));
    var slope = list.Sum(point => (point.X - meanX) * (point.Y - meanY)) / list.Sum(point => (point.X - meanX) * (point.X - meanX));
    return (slope, meanY - slope * meanX);
}

// On control/kinds, per kind of request: in how many loads the handler saw it, the browser held it for the handler, the server received it,
// and the page's own list has it.
void PrintKinds(List<string> requestFiles, List<string> serverFiles, List<Row> rows)
{
    if (serverFiles.Count == 0) return;
    string[] kinds = ["start", "document", "stylesheet", "font", "script", "image", "data-image", "iframe", "iframe-image", "gate", "favicon", "fetch", "xhr", "post",
        "cors-preflight", "cors", "beacon", "worker", "worker-fetch", "websocket", "missing", "redirect", "redirected"];
    var server = serverFiles.SelectMany(ReadTsv).GroupBy(field => field("token")).ToDictionary(group => group.Key, group => group.Select(field => field("kind")).ToHashSet());
    var keyOfLoad = rows.GroupBy(row => row.LoadId).ToDictionary(group => group.Key, group => group.First().Library);
    var loads = requestFiles.SelectMany(ReadTsv).Where(field => field("site").Contains("/control/kinds")).GroupBy(field => field("load")).Select(load =>
    {
        var lines = load.Select(field => (Source: field("source"), Kind: KindOf(field("url"), field("method")), Blocked: field("blocked") == "true")).ToList();
        var token = load.Select(field => Regex.Match(field("url"), @"/control/kinds/(\w+)/").Groups[1].Value).FirstOrDefault(value => value != "") ?? "";
        var first = load.First();
        return (Library: keyOfLoad.GetValueOrDefault(first("load"), first("library")), Test: $"{first("test")} on {first("site")}", Lines: lines, Server: server.GetValueOrDefault(token, []));
    }).ToList();
    if (loads.Count == 0) return;
    var libraries = keys.Where(key => loads.Any(load => load.Library == key)).ToArray();
    const int width = 26;
    Console.WriteLine("control/kinds, per kind of request, in how many loads: the handler saw it / the browser held it for the handler / the server received it / the page's list has it");
    foreach (var test in loads.Select(load => load.Test).Distinct().Order())
    {
        Console.WriteLine($"{test} ({string.Join(", ", libraries.Select(library => $"{library} {loads.Count(load => load.Library == library && load.Test == test)} loads"))})");
        Console.WriteLine("kind".PadRight(16) + string.Concat(libraries.Select(library => library.PadRight(width))));
        foreach (var kind in kinds)
        {
            var cells = libraries.Select(library =>
            {
                var these = loads.Where(load => load.Library == library && load.Test == test).ToList();
                if (these.Count == 0) return "-".PadRight(width);
                var seen = these.Count(load => load.Lines.Any(line => line.Source == "handler" && line.Kind == kind));
                var held = these.Count(load => load.Lines.Any(line => line.Source == "handler" && line.Kind == kind && line.Blocked));
                var received = these.Count(load => load.Server.Contains(kind));
                var listed = these.Count(load => load.Lines.Any(line => line.Source == "page" && line.Kind == kind));
                return $"{seen,2} / {held,2} / {received,2} / {listed,2}".PadRight(width);
            });
            Console.WriteLine(kind.PadRight(16) + string.Concat(cells));
        }
        Console.WriteLine();
    }

    static string KindOf(string url, string method)
    {
        if (url.StartsWith("data:")) return "data-image";
        if (Regex.IsMatch(url, @"/control/kinds/?$")) return "start";
        var kind = Regex.Match(url, @"/control/kinds/\w+/([\w-]+)").Groups[1].Value;
        return kind == "cors" && method == "OPTIONS" ? "cors-preflight" : kind == "" ? "other" : kind;
    }
}

void PrintRequestDifferences(List<Request> requests, List<Row> rows)
{
    var libraries = keys.Where(key => rows.Any(row => row.Library == key)).ToArray();
    var keyOfLoad = rows.GroupBy(row => row.LoadId).ToDictionary(group => group.Key, group => group.First().Library);
    string Key(Request request) => keyOfLoad.GetValueOrDefault(request.Load, request.Library);
    foreach (var group in requests.Where(request => request.Source == "handler").GroupBy(request => (request.Test, request.Site)))
    {
        var loads = requests.Where(request => request.Test == group.Key.Test && request.Site == group.Key.Site).GroupBy(request => request.Load).ToList();
        var counts = new Dictionary<string, Dictionary<string, (int Handler, int Page, int Unblocked)>>();
        foreach (var load in loads)
        {
            var library = Key(load.First());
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

        var loadCounts = libraries.Select(library => $"{library} {loads.Count(load => Key(load.First()) == library)}");
        Console.WriteLine($"{group.Key.Test} on {group.Key.Site}: requests started before the load event, URLs not in both the handler's list and the page's");
        Console.WriteLine($"loads with the URL in the handler's list only (h), the page's only (p), seen but not blocked (u); loads: {string.Join(", ", loadCounts)}");
        Console.WriteLine(string.Concat(libraries.Select(library => (library switch { "Dramaturge-cd" => "DrCd", "Selenium-uc" => "SeUc", "Playwright-server" => "PwSv", _ => library[..3] }).PadRight(8))) + "url");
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

static double Median(IEnumerable<double> values)
{
    var sorted = values.Order().ToList();
    return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}

record Row(string Run, string LoadId, string Library, string Scenario, string Variant, string Site, double DomContentLoaded, double Load, double Page, double Seen, double Held, double HoldMs, double Finish, string Viewport, string Grid, double Latency,
    string Launch, string Round, double NextCommand, double HandlerErrors, string Outcome, string BrowserVersion, double PageTotal);

record Request(string Load, string Library, string Test, string Site, string Source, string Url, string Blocked);

record TrxResult(string Test, string Site, string Outcome, string Message);

static class ControlLog
{
    public static string? Path { get; set; }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentDictionary<string, bool>> Seen = new();

    public static void Write(string token, string kind, string method, string url)
    {
        Seen.GetOrAdd(token, _ => new()).TryAdd(kind, true);
        if (Path is null) return;
        lock (Seen)
        {
            if (!File.Exists(Path)) File.AppendAllText(Path, "time\ttoken\tkind\tmethod\turl\n");
            File.AppendAllText(Path, $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}\t{token}\t{kind}\t{method}\t{url}\n");
        }
    }

    public static bool Arrived(string token, IEnumerable<string> kinds) => Seen.TryGetValue(token, out var seen) && kinds.All(seen.ContainsKey);
}
