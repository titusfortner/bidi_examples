using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Playwright;

namespace Playwright;

public abstract class BrowserTest
{
    private IPlaywright playwright = null!;
    protected IBrowser Browser { get; private set; } = null!;
    protected IBrowserContext Context { get; private set; } = null!;
    protected IPage Page { get; private set; } = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task StartBrowser()
    {
        BenchmarkRow.Position++;
        playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        var browserType = Environment.GetEnvironmentVariable("BROWSER") ?? "chromium";
        var headless = Environment.GetEnvironmentVariable("HEADED") is null;
        var firefoxUserPrefs = new Dictionary<string, object> { ["devtools.jsonview.enabled"] = false };
        if (Environment.GetEnvironmentVariable("BENCHMARK_PLAYWRIGHT_SERVER") is { } server)
        {
            // Playwright's server launches the browser beside itself; it takes executablePath and firefoxUserPrefs only when started with --unsafe.
            var launchOptions = new JsonObject { ["headless"] = headless, ["firefoxUserPrefs"] = JsonSerializer.SerializeToNode(firefoxUserPrefs) };
            if (browserType == "chromium") launchOptions["executablePath"] = Environment.GetEnvironmentVariable("BENCHMARK_CHROME");
            Browser = await playwright[browserType].ConnectAsync(server, new() { Headers = new Dictionary<string, string> { ["x-playwright-launch-options"] = launchOptions.ToJsonString() } });
        }
        else
        {
            Browser = await playwright[browserType].LaunchAsync(new()
            {
                Headless = headless,
                FirefoxUserPrefs = firefoxUserPrefs,
                // The benchmark runner pins one Chrome for Testing build for all three libraries; on a grid the grid starts it.
                ExecutablePath = browserType == "chromium" && Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is null ? Environment.GetEnvironmentVariable("BENCHMARK_CHROME") : null,
            });
        }
        Context = await Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 720 } });
        // The news page's load event can take longer than the 30 s default, and a timed-out load writes no row.
        Context.SetDefaultNavigationTimeout(600_000);
        Page = await Context.NewPageAsync();
    }

    [TestCleanup]
    public async Task StopBrowser()
    {
        if (Browser is not null) await Browser.CloseAsync();
        playwright?.Dispose();
    }
}

// The first load of a process is slower, so every benchmark process starts with one load that writes no row.
[TestClass]
public static class BenchmarkWarmUp
{
    [AssemblyInitialize]
    public static async Task LoadOnceAsync(TestContext context)
    {
        if (Environment.GetEnvironmentVariable("BENCHMARK") is null) return;
        var clock = Stopwatch.StartNew();
        var test = new WarmUpLoad();
        try
        {
            await test.StartBrowser();
            await test.Load(BenchmarkRow.WarmUpUrl);
            BenchmarkRow.RecordLaunch(clock.Elapsed, null, await test.Settings());
        }
        catch (Exception exception)
        {
            BenchmarkRow.RecordLaunch(clock.Elapsed, exception);
        }
        finally
        {
            await test.StopBrowser();
        }
    }

    private sealed class WarmUpLoad : BrowserTest
    {
        public Task Load(string url) => Page.GotoAsync(url);

        public Task<string> Settings() => Page.EvaluateAsync<string>(BenchmarkRow.PageSettings);
    }
}

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class BenchmarkOnlyAttribute : ConditionBaseAttribute
{
    public BenchmarkOnlyAttribute() : base(ConditionMode.Include)
    {
        IgnoreMessage = "benchmark: set BENCHMARK to the file rows are appended to";
    }

    public override bool IsConditionMet => Environment.GetEnvironmentVariable("BENCHMARK") is not null;

    public override string GroupName => "BenchmarkOnly";
}

public static class BenchmarkRow
{
    public const string Header = "run\tload\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\tpage_requests\trequests_seen\trequests_held\thold_ms\tpage_requests_total\trequests_seen_total\tfinish_ms\tviewport\tgrid\tlatency_ms\tlaunch\tbrowser_binary\tround\tposition\tnavigated_ms\tnext_command_ms\thandler_errors\toutcome\tuser_context";

    public const string RequestsHeader = "run\tload\tlibrary\ttest\tsite\tsource\tmethod\turl\tstatus\tblocked\tinitiator\tstarted_ms\tbefore_load\tfinished_ms";

    public const string ErrorsHeader = "run\tload\tlibrary\ttest\tsite\terror";

    public const string WarmUpUrl = "http://127.0.0.1:8740/control/burst/10";

    // The number of browsers this process has started, the warm-up load's being the first.
    public static int Position { get; set; }

    public static string Launch =>
        Environment.GetEnvironmentVariable("BENCHMARK_PLAYWRIGHT_SERVER") is not null ? "server" : Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is null ? "pipe" : "grid";

    public static string UserContext => "new";

    public const string PageSettings = "() => JSON.stringify({ devicePixelRatio, colorScheme: matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light', language: navigator.language, viewport: innerWidth + 'x' + innerHeight, userAgent: navigator.userAgent })";

    public static double Now() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;

    public static void Append(TestContext context, string site, string pageJson,
        IReadOnlyCollection<(string Method, string Url, int? Status, bool? Blocked, double? Started)> handler,
        IReadOnlyCollection<(double Started, TimeSpan Hold)> holds, double? finished = null, string? variant = null,
        IReadOnlyCollection<(string Url, double? Started, double Finished)>? handled = null,
        IReadOnlyCollection<Exception>? errors = null, double? navigated = null, double? nextCommand = null)
    {
        var path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        var page = JsonNode.Parse(pageJson)!;
        var run = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual";
        var load = Guid.NewGuid().ToString("N")[..8];
        var test = $"{context.FullyQualifiedTestClassName!.Split('.').Last()}.{context.TestName}{(variant is null ? "" : $"({variant})")}";
        var timeOrigin = (double)page["timeOrigin"]!;
        var loadEventEnd = (double)page["loadEventEnd"]!;
        var pageRequests = page["requests"]!.AsArray()
            .Select(request => (Url: (string)request!["url"]!, Started: (double)request["startTime"]!, Status: request["status"]?.ToString() ?? "", Initiator: (string?)request["initiator"] ?? ""))
            .ToList();
        var beforeLoad = StartedBeforeLoad(pageJson);
        var seen = handler.Where(request => beforeLoad(request.Url, request.Started) == true).ToList();
        string Since(double? time) => time is double value ? (value - timeOrigin).ToString("F1", CultureInfo.InvariantCulture) : "";
        string[] fields =
        [
            run, load,
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Playwright", typeof(IPage).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version,
            Environment.GetEnvironmentVariable("BROWSER") ?? "chromium", (string)page["browserVersion"]!,
            test, site,
            ((double)page["domContentLoadedEventEnd"]!).ToString("F1", CultureInfo.InvariantCulture),
            loadEventEnd.ToString("F1", CultureInfo.InvariantCulture),
            pageRequests.Count(request => request.Started < loadEventEnd).ToString(CultureInfo.InvariantCulture),
            seen.Count.ToString(CultureInfo.InvariantCulture),
            seen.Count(request => request.Blocked == true).ToString(CultureInfo.InvariantCulture),
            holds.Where(hold => hold.Started - timeOrigin < loadEventEnd).Sum(hold => hold.Hold.TotalMilliseconds).ToString("F1", CultureInfo.InvariantCulture),
            pageRequests.Count.ToString(CultureInfo.InvariantCulture),
            handler.Count.ToString(CultureInfo.InvariantCulture),
            Since(finished),
            (string?)page["viewport"] ?? "",
            (Environment.GetEnvironmentVariable("BENCHMARK_PLAYWRIGHT_SERVER") ?? Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL")) is { } grid ? new Uri(grid).Authority : "",
            Environment.GetEnvironmentVariable("BENCHMARK_LATENCY_MS") ?? "",
            Launch,
            Environment.GetEnvironmentVariable("BENCHMARK_CHROME") ?? "",
            Environment.GetEnvironmentVariable("BENCHMARK_ROUND") ?? "",
            Position.ToString(CultureInfo.InvariantCulture),
            Since(navigated),
            Since(nextCommand),
            (errors?.Count ?? 0).ToString(CultureInfo.InvariantCulture),
            "loaded",
            UserContext,
        ];
        if (!File.Exists(path)) File.AppendAllText(path, Header + "\n");
        File.AppendAllText(path, string.Join('\t', fields) + "\n");

        string Line(string source, string method, string url, string status, string blocked, string initiator, double? started, bool? beforeLoad, double? handlerFinished = null) =>
            string.Join('\t', run, load, "Playwright", test, site, source, method, url, status, blocked, initiator,
                started?.ToString("F1", CultureInfo.InvariantCulture) ?? "", beforeLoad?.ToString().ToLowerInvariant() ?? "",
                handlerFinished?.ToString("F1", CultureInfo.InvariantCulture) ?? "");
        var unmatched = (handled ?? []).ToList();
        double? HandlerFinished(string url, double? started)
        {
            var index = unmatched.FindIndex(entry => entry.Url == url && entry.Started == started);
            if (index < 0) return null;
            var entryFinished = unmatched[index].Finished;
            unmatched.RemoveAt(index);
            return entryFinished - timeOrigin;
        }
        var lines = handler
            .Select(request => Line("handler", request.Method, request.Url, request.Status?.ToString(CultureInfo.InvariantCulture) ?? "", request.Blocked?.ToString().ToLowerInvariant() ?? "", "",
                request.Started - timeOrigin, beforeLoad(request.Url, request.Started), HandlerFinished(request.Url, request.Started)))
            .Concat(pageRequests.Select(request => Line("page", "", request.Url, request.Status, "", request.Initiator, request.Started, request.Started < loadEventEnd)))
            .ToList();
        var requestsPath = Path.ChangeExtension(path, ".requests.tsv");
        if (!File.Exists(requestsPath)) File.AppendAllText(requestsPath, RequestsHeader + "\n");
        File.AppendAllLines(requestsPath, lines);

        if (errors is not { Count: > 0 }) return;
        var errorsPath = Path.ChangeExtension(path, ".errors.tsv");
        if (!File.Exists(errorsPath)) File.AppendAllText(errorsPath, ErrorsHeader + "\n");
        File.AppendAllLines(errorsPath, errors.Select(error => string.Join('\t', run, load, "Playwright", test, site, OneLine(error))));
    }

    // On the control page every URL is requested once, so the page's own start time places every library's requests the same way.
    public static Func<string, double?, bool?> StartedBeforeLoad(string pageJson)
    {
        var page = JsonNode.Parse(pageJson)!;
        var timeOrigin = (double)page["timeOrigin"]!;
        var loadEventEnd = (double)page["loadEventEnd"]!;
        var requests = page["requests"]!.AsArray().Select(request => (Url: (string)request!["url"]!, Started: (double)request["startTime"]!)).ToList();
        var once = requests.GroupBy(request => request.Url).Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single().Started);
        var startedBeforeLoad = requests.Where(request => request.Started < loadEventEnd).Select(request => request.Url).ToHashSet();
        var startedAfterLoad = requests.Where(request => request.Started >= loadEventEnd).Select(request => request.Url).ToHashSet();
        return (url, started) => once.TryGetValue(url, out var pageStarted) ? pageStarted < loadEventEnd
            : started is double time ? time - timeOrigin < loadEventEnd
            : startedBeforeLoad.Contains(url) ? true : startedAfterLoad.Contains(url) ? false : null;
    }

    public static string OneLine(Exception error) => $"{error.GetType().Name}: {error.Message}".ReplaceLineEndings(" / ").Replace('\t', ' ');

    // Writes the command lines of the browser and driver processes the warm-up load started, once per process.
    public static void RecordLaunch(TimeSpan warmUp, Exception? error, string? page = null)
    {
        if (Environment.GetEnvironmentVariable("BENCHMARK_LAUNCHES") is not { } path) return;
        var root = int.TryParse(Environment.GetEnvironmentVariable("BENCHMARK_PLAYWRIGHT_SERVER_PID") ?? Environment.GetEnvironmentVariable("BENCHMARK_GRID_PID"), out var serverPid) ? serverPid : Environment.ProcessId;
        var record = new JsonObject
        {
            ["run"] = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            ["round"] = Environment.GetEnvironmentVariable("BENCHMARK_ROUND") ?? "",
            ["library"] = "Playwright",
            ["launch"] = Launch,
            ["user_context"] = UserContext,
            ["page"] = page is null ? null : JsonNode.Parse(page),
            ["browser_binary"] = Environment.GetEnvironmentVariable("BENCHMARK_CHROME") ?? "",
            ["warm_up_ms"] = Math.Round(warmUp.TotalMilliseconds),
            ["error"] = error is null ? null : OneLine(error),
            ["processes"] = new JsonArray([.. LaunchedProcesses(root, warmUp).Select(process => (JsonNode)new JsonObject { ["pid"] = process.Pid, ["parent"] = process.Parent, ["command"] = process.Command })]),
        };
        lock (typeof(BenchmarkRow)) File.AppendAllText(path, record.ToJsonString() + "\n");
    }

    private static List<(int Pid, int Parent, string Command)> LaunchedProcesses(int root, TimeSpan within)
    {
        var ps = Process.Start(new ProcessStartInfo("ps", "-axww -o pid=,ppid=,etime=,command=") { RedirectStandardOutput = true })!;
        var lines = ps.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        ps.WaitForExit();
        var all = lines.Select(line => line.Trim().Split(' ', 4, StringSplitOptions.RemoveEmptyEntries)).Where(parts => parts.Length == 4)
            .Select(parts => (Pid: int.Parse(parts[0]), Parent: int.Parse(parts[1]), Age: Age(parts[2]), Command: parts[3])).ToList();
        var below = new HashSet<int> { root };
        for (var added = true; added;)
        {
            added = false;
            foreach (var process in all.Where(process => below.Contains(process.Parent) && below.Add(process.Pid))) added = true;
        }
        // Renderer, GPU and crash handler processes are the browser's own; their command lines say nothing about the launch.
        return [.. all.Where(process => process.Pid != root && below.Contains(process.Pid) && process.Age <= within.TotalSeconds + 2
                && !process.Command.Contains("--type=") && !process.Command.Contains("crashpad") && !process.Command.StartsWith("ps "))
            .Select(process => (process.Pid, process.Parent, process.Command))];

        static double Age(string elapsed)
        {
            var dayParts = elapsed.Split('-');
            var clock = dayParts[^1].Split(':').Select(double.Parse).Reverse().ToArray();
            return (dayParts.Length == 2 ? double.Parse(dayParts[0]) * 86400 : 0) + clock[0] + (clock.Length > 1 ? clock[1] * 60 : 0) + (clock.Length > 2 ? clock[2] * 3600 : 0);
        }
    }
}
