// Runs the Benchmark/ tests of the three .NET projects round by round and prints the comparison.
//   dotnet run benchmark.cs -- [rounds] [site or scenario ...] [--data <dir>] [--grid <url> | --latency <ms>[,<ms>...]]
// --latency starts a Selenium Grid (the jar SELENIUM_SERVER_JAR names) behind Toxiproxy and runs every round at each round-trip latency.
//   dotnet run benchmark.cs -- <data dir>      prints every run in that directory, one line per run
//   dotnet run benchmark.cs -- --serve         serves only the control page, for running a test by hand
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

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
var serve = false;
string? grid = Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL");
int[] latencies = [];
var data = Path.Combine("..", ".local", "research", "network-handler-perf-data");
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--data") data = args[++i];
    else if (args[i] == "--grid") grid = args[++i];
    else if (args[i] == "--latency") latencies = [.. args[++i].Split(',').Select(int.Parse)];
    else if (args[i] == "--serve") serve = true;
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

Directory.CreateDirectory(data);
var run = $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{rounds}r{(latencies.Length > 0 ? "-latency" : grid is null ? "" : "-grid")}";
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

var servers = new List<Process>();
using var http = new HttpClient();
using var controlPage = ServeControlPage();
var failed = false;
try
{
    string? toxics = null;
    if (latencies.Length > 0)
    {
        var (toxiproxyPort, proxyPort, gridPort) = (FreePort(), FreePort(), FreePort());
        grid = $"http://127.0.0.1:{proxyPort}";
        toxics = $"http://127.0.0.1:{toxiproxyPort}/proxies/grid/toxics";
        var log = new StreamWriter(Path.ChangeExtension(file, ".servers.log")) { AutoFlush = true };
        Serve("toxiproxy-server", $"-host 127.0.0.1 -port {toxiproxyPort}", log);
        // The grid builds each session's WebSocket URLs from --grid-url, so BiDi and CDP traffic goes through the proxy too.
        Serve("java", $"-jar \"{jar}\" standalone --host 127.0.0.1 --port {gridPort} --grid-url {grid} --selenium-manager true", log);
        if (!await Answers($"http://127.0.0.1:{toxiproxyPort}/version", "") ||
            !(await http.PostAsync($"http://127.0.0.1:{toxiproxyPort}/proxies", Json(new JsonObject { ["name"] = "grid", ["listen"] = $"127.0.0.1:{proxyPort}", ["upstream"] = $"127.0.0.1:{gridPort}" }))).IsSuccessStatusCode ||
            !await Answers($"{grid}/status", "\"ready\": true"))
        {
            Console.Error.WriteLine($"Toxiproxy or the grid did not start: see {Path.ChangeExtension(file, ".servers.log")}");
            return 1;
        }
        var node = JsonNode.Parse(await http.GetStringAsync($"{grid}/status"))!["value"]!["nodes"]![0]!;
        Console.WriteLine($"Selenium Grid {node["version"]} on port {gridPort} behind Toxiproxy on port {proxyPort}");
    }

    var environment = new Dictionary<string, string> { ["BENCHMARK"] = file, ["BENCHMARK_RUN"] = run };
    if (grid is not null) environment["SELENIUM_REMOTE_URL"] = grid;
    Console.WriteLine($"run {run}: {rounds} rounds, filter {filter}, {(grid is null ? "local browsers" : $"grid {new Uri(grid).Authority}")}, rows to {file}");
    var runClock = Stopwatch.StartNew();
    for (var round = 1; round <= rounds; round++)
    {
        var roundClock = Stopwatch.StartNew();
        foreach (var latency in latencies.Length == 0 ? new int?[] { null } : [.. latencies])
        {
            var at = "";
            if (latency is int ms)
            {
                foreach (var stream in new[] { "upstream", "downstream" }) await http.DeleteAsync($"{toxics}/{stream}");
                // Half the round trip each way, as a real distance would add it.
                foreach (var (stream, half) in new[] { ("upstream", ms / 2), ("downstream", ms - ms / 2) }.Where(toxic => toxic.Item2 > 0))
                {
                    (await http.PostAsync(toxics, Json(new JsonObject { ["name"] = stream, ["type"] = "latency", ["stream"] = stream, ["attributes"] = new JsonObject { ["latency"] = half } }))).EnsureSuccessStatusCode();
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
                Console.WriteLine($"round {round}/{rounds} {at}a status request to the grid takes {Median(trips):F0} ms");
            }

            foreach (var (library, project) in projects)
            {
                var clock = Stopwatch.StartNew();
                var (exitCode, output) = Dotnet($"test {project} --no-build --filter \"{filter}\"", environment);
                var summary = output.Split('\n').LastOrDefault(line => line.Contains("Total:") || line.Contains("No test matches"))?.Trim() ?? "no summary";
                Console.WriteLine($"round {round}/{rounds} {at}{library,-10} {clock.Elapsed.TotalSeconds,5:F1} s  {summary}");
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
        }
        Console.WriteLine($"round {round}/{rounds} took {roundClock.Elapsed.TotalSeconds:F1} s");
    }
    Console.WriteLine($"run took {runClock.Elapsed.TotalSeconds:F1} s");
    Console.WriteLine();
}
finally
{
    foreach (var server in servers) server.Kill(entireProcessTree: true);
}

if (File.Exists(file)) PrintTables(ReadRows(file).ToList(), perRun: false);
var requestsFile = Path.ChangeExtension(file, ".requests.tsv");
if (File.Exists(requestsFile)) PrintRequestDifferences(ReadRequests(requestsFile).ToList());
return failed ? 1 : 0;

HttpListener ServeControlPage()
{
    var listener = new HttpListener();
    listener.Prefixes.Add($"http://127.0.0.1:{controlPort}/");
    try
    {
        listener.Start();
    }
    catch (HttpListenerException exception)
    {
        Console.Error.WriteLine($"control page not served, port {controlPort}: {exception.Message}");
        return listener;
    }
    _ = Task.Run(async () =>
    {
        while (listener.IsListening)
        {
            try
            {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => AnswerControlPage(context));
            }
            catch (Exception) when (!listener.IsListening)
            {
            }
        }
    });
    return listener;
}

// /control/burst/{n}: n scripts in the document. /control/chain/{n}: n scripts, each adding the next. ?data={k} adds k data: URL images.
static void AnswerControlPage(HttpListenerContext context)
{
    var path = context.Request.Url!.AbsolutePath.Trim('/').Split('/');
    var dataUrls = int.TryParse(context.Request.QueryString["data"], out var k) ? k : 0;
    var (type, body) = path switch
    {
        ["control", "burst", var n] when int.TryParse(n, out var count) =>
            ("text/html", Document($"burst {count}", string.Concat(Enumerable.Range(1, count).Select(i => $"<script src=\"/control/burst/{count}/{i}.js\"></script>")))),
        ["control", "chain", var n] when int.TryParse(n, out var count) =>
            ("text/html", Document($"chain {count}", count > 0 ? $"<script src=\"/control/chain/{count}/1.js\"></script>" : "")),
        ["control", "burst", _, var name] when name.EndsWith(".js") => ("text/javascript", ""),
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
        $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head><body>{subresources}" +
        string.Concat(Enumerable.Range(1, dataUrls).Select(i => $"<img src=\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' id='d{i}'/%3E\">")) +
        "</body></html>";
}

void Serve(string command, string arguments, StreamWriter log)
{
    var server = new Process { StartInfo = new ProcessStartInfo(command, arguments) { RedirectStandardOutput = true, RedirectStandardError = true } };
    DataReceivedEventHandler write = (_, line) => { if (line.Data is not null) lock (log) log.WriteLine(line.Data); };
    server.OutputDataReceived += write;
    server.ErrorDataReceived += write;
    server.Start();
    server.BeginOutputReadLine();
    server.BeginErrorReadLine();
    servers.Add(server);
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
        yield return name => columns.TryGetValue(name, out var index) ? fields[index] : "";
    }
}

static IEnumerable<Row> ReadRows(string path) => ReadTsv(path).Select(field =>
{
    double Number(string name) => double.TryParse(field(name), CultureInfo.InvariantCulture, out var value) ? value : double.NaN;
    double Count(string name) => field("page_requests_total") == "" ? double.NaN : Number(name);
    var test = field("test").Split('.', 2);
    return new Row(field("run"), field("library"), test[0], test[1], field("site"),
        Number("dom_content_loaded_ms"), Number("load_ms"), Count("page_requests"), Count("requests_seen"), Count("requests_held"), Count("hold_ms"), Number("finish_ms"), field("viewport"), field("grid"), Number("latency_ms"));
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
        // A line is one variant in one run at one latency; runs are told apart only when several are printed.
        var series = group.OrderBy(row => perRun ? row.Run : "").ThenBy(row => row.Latency).Select(Series).Distinct().ToList();
        var lines = variants.SelectMany(variant => series.Select(run => (Variant: variant, Run: run))).ToList();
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

        if (group.Select(row => row.Latency).Where(latency => !double.IsNaN(latency)).Distinct().Count() > 1)
        {
            Console.WriteLine("round trips the load waited on: the slope of loadEventEnd ms against round-trip latency ms over the loads (least squares), then the time at no latency");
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
                var loads = Select(group.Key.Site, library, run, group.Key.Scenario, variant).ToList();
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
                    var loads = Select(group.Key.Site, library, run, group.Key.Scenario, variant).Select(time).Where(value => !double.IsNaN(value)).ToList();
                    if (loads.Count == 0) return "-".PadRight(32);
                    var baseline = Select(group.Key.Site, library, run, "LogTest", "Baseline").Select(row => row.Load).ToList();
                    var difference = baseline.Count == 0 ? "" : $"{Median(loads) - Median(baseline),+6:+0;-0;0}";
                    return $"{Median(loads),5:F0} [{loads.Min():F0}-{loads.Max():F0}] ({loads.Count}) {difference}".PadRight(32);
                });
                Console.WriteLine($"{variant} {run}".Trim().PadRight(label) + string.Concat(cells));
            }
        }

        void PrintFits(Func<Row, double> time)
        {
            Console.WriteLine("variant".PadRight(label) + string.Concat(libraries.Select(library => library.PadRight(32))));
            foreach (var variant in variants)
            {
                foreach (var run in perRun ? group.Select(row => row.Run).Distinct().Order() : new[] { "" }.Order())
                {
                    var cells = libraries.Select(library =>
                    {
                        var points = group.Where(row => row.Library == library && row.Variant == variant && (!perRun || row.Run == run))
                            .Select(row => (X: row.Latency, Y: time(row))).Where(point => !double.IsNaN(point.X) && !double.IsNaN(point.Y)).ToList();
                        if (points.Select(point => point.X).Distinct().Count() < 2) return "-".PadRight(32);
                        var (meanX, meanY) = (points.Average(point => point.X), points.Average(point => point.Y));
                        var slope = points.Sum(point => (point.X - meanX) * (point.Y - meanY)) / points.Sum(point => (point.X - meanX) * (point.X - meanX));
                        return $"{slope,6:F1} trips {meanY - slope * meanX,6:F0} ms ({points.Count})".PadRight(32);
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

static double Median(IEnumerable<double> values)
{
    var sorted = values.Order().ToList();
    return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}

record Row(string Run, string Library, string Scenario, string Variant, string Site, double DomContentLoaded, double Load, double Page, double Seen, double Held, double HoldMs, double Finish, string Viewport, string Grid, double Latency);

record Request(string Load, string Library, string Test, string Site, string Source, string Url, string Blocked);
