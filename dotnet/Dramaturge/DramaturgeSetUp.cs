using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.Browsers;
using Dramaturge.MSTest;

namespace DramaturgeExamples;

[TestClass]
public static class DramaturgeSetUp
{
    [AssemblyInitialize]
    public static async Task InitializeAsync(TestContext context)
    {
        DramaturgeAssemblyFixture.Register(new BrowserFromEnvironment());
        if (Environment.GetEnvironmentVariable("BENCHMARK") is not null) await WarmUpAsync();
    }

    // The first load of a process is slower, so every benchmark process starts with one load that writes no row.
    private static async Task WarmUpAsync()
    {
        Stopwatch clock = Stopwatch.StartNew();
        WarmUpLoad test = new();
        try
        {
            await test.StartBrowserAsync();
            await test.LoadAsync(BenchmarkRow.WarmUpUrl);
            BenchmarkRow.RecordLaunch(clock.Elapsed, null, await test.SettingsAsync());
        }
        catch (Exception exception)
        {
            BenchmarkRow.RecordLaunch(clock.Elapsed, exception);
        }
        finally
        {
            await test.StopBrowserAsync();
        }
    }

    private sealed class WarmUpLoad : NewBrowserPageTest
    {
        public Task LoadAsync(string url) => Page.NavigateAsync(url);

        public Task<string> SettingsAsync() => Page.EvaluateAsync<string>(BenchmarkRow.PageSettings);
    }

    [AssemblyCleanup]
    public static Task CleanupAsync() => DramaturgeAssemblyFixture.CloseAsync();
}

public class BrowserFromEnvironment : DramaturgeAssemblyFixture
{
    protected override BrowserLauncherBuilder ConfigureLauncher(BrowserLauncherBuilder builder) => CreateLauncher();

    public static BrowserLauncherBuilder CreateLauncher()
    {
        BrowserKind browser = Enum.Parse<BrowserKind>(Environment.GetEnvironmentVariable("BROWSER") ?? "chrome", ignoreCase: true);
        var headless = Environment.GetEnvironmentVariable("HEADED") is null;
        BrowserLauncherBuilder launcher = BrowserLauncher.Configure(browser);

        if (Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is { } grid)
        {
            // A grid launcher rejects launch options; the browser's settings go in as session capabilities.
            launcher.LaunchUsingRemoteGrid(new Uri(grid));
            if (browser == BrowserKind.Firefox)
            {
                launcher.WithSessionCapability("moz:firefoxOptions", new Dictionary<string, object>
                {
                    ["args"] = headless ? new[] { "-headless" } : [],
                    ["prefs"] = new Dictionary<string, object> { ["devtools.jsonview.enabled"] = false },
                });
            }
            else if (headless)
            {
                launcher.WithSessionCapability(browser == BrowserKind.Edge ? "ms:edgeOptions" : "goog:chromeOptions",
                    new Dictionary<string, object> { ["args"] = new[] { "--headless" } });
            }

            return launcher;
        }

        launcher.WithHeadlessOption(headless);
        // The benchmark runner pins one Chrome for Testing build and its chromedriver (CHROMEDRIVER_EXECUTABLE) for all three libraries.
        if (browser == BrowserKind.Chrome && Environment.GetEnvironmentVariable("BENCHMARK_CHROME") is { } binary) launcher.AtLocation(binary);
        if (browser == BrowserKind.Firefox && Environment.GetEnvironmentVariable("BENCHMARK_FIREFOX") is { } firefox) launcher.AtLocation(firefox);
        if (Environment.GetEnvironmentVariable("BENCHMARK_DRAMATURGE_LAUNCH") == "chromedriver") launcher.LaunchUsingDriver();
        if (browser == BrowserKind.Firefox)
        {
            launcher.WithBrowserOptions(new FirefoxLaunchOptions { Preferences = { ["devtools.jsonview.enabled"] = false } });
        }

        return launcher;
    }
}

// PageTest shares one browser process per invocation; benchmark tests each start their own, as Selenium and Playwright do.
public abstract class NewBrowserPageTest
{
    private BrowserGroup group = null!;

    public TestContext TestContext { get; set; } = null!;

    protected Browser Browser { get; private set; } = null!;

    protected Page Page { get; private set; } = null!;

    [TestInitialize]
    public async Task StartBrowserAsync()
    {
        BenchmarkRow.Position++;
        // The news page's load event can take longer than the 30 s default, and a timed-out load writes no row.
        group = await BrowserGroup.LaunchAsync(BrowserFromEnvironment.CreateLauncher(), new DramaturgeOptions { NavigationTimeout = TimeSpan.FromMinutes(10) });
        Browser = await group.CreateBrowserAsync(new BrowserOptions { Viewport = new() { Width = 1280, Height = 720 } });
        Page = await Browser.NewPageAsync();
    }

    [TestCleanup]
    public async Task StopBrowserAsync()
    {
        if (group is not null) await group.DisposeAsync();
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

    public static string Launch => Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is not null ? "grid"
        : Environment.GetEnvironmentVariable("BENCHMARK_DRAMATURGE_LAUNCH") == "chromedriver" ? "chromedriver" : "websocket";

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
            "Dramaturge", typeof(Page).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0],
            Environment.GetEnvironmentVariable("BROWSER") ?? "chrome", (string)page["browserVersion"]!,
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
            Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is { } grid ? new Uri(grid).Authority : "",
            Environment.GetEnvironmentVariable("BENCHMARK_LATENCY_MS") ?? "",
            Launch,
            Environment.GetEnvironmentVariable("BENCHMARK_CHROME") ?? Environment.GetEnvironmentVariable("BENCHMARK_FIREFOX") ?? "",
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
            string.Join('\t', run, load, "Dramaturge", test, site, source, method, url, status, blocked, initiator,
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
        File.AppendAllLines(errorsPath, errors.Select(error => string.Join('\t', run, load, "Dramaturge", test, site, OneLine(error))));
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
        var root = int.TryParse(Environment.GetEnvironmentVariable("BENCHMARK_GRID_PID"), out var gridPid) ? gridPid : Environment.ProcessId;
        var record = new JsonObject
        {
            ["run"] = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            ["round"] = Environment.GetEnvironmentVariable("BENCHMARK_ROUND") ?? "",
            ["library"] = "Dramaturge",
            ["launch"] = Launch,
            ["user_context"] = UserContext,
            ["page"] = page is null ? null : JsonNode.Parse(page),
            ["browser_binary"] = Environment.GetEnvironmentVariable("BENCHMARK_CHROME") ?? Environment.GetEnvironmentVariable("BENCHMARK_FIREFOX") ?? "",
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
