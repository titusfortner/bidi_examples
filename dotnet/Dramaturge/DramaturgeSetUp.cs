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
    public static void Initialize(TestContext context) => DramaturgeAssemblyFixture.Register(new BrowserFromEnvironment());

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
        // The news page's load event can take longer than the 30 s default, and a timed-out load writes no row.
        group = await BrowserGroup.LaunchAsync(BrowserFromEnvironment.CreateLauncher(), new DramaturgeOptions { NavigationTimeout = TimeSpan.FromMinutes(2) });
        Browser = await group.CreateBrowserAsync(new BrowserOptions { Viewport = new() { Width = 1280, Height = 720 } });
        Page = await Browser.NewPageAsync();
    }

    [TestCleanup]
    public async Task StopBrowserAsync()
    {
        await group.DisposeAsync();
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
    public const string Header = "run\tload\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\tpage_requests\trequests_seen\trequests_held\thold_ms\tpage_requests_total\trequests_seen_total\tfinish_ms\tviewport\tgrid\tlatency_ms";

    public const string RequestsHeader = "run\tload\tlibrary\ttest\tsite\tsource\tmethod\turl\tstatus\tblocked\tinitiator\tstarted_ms\tbefore_load\tfinished_ms";

    public static void Append(TestContext context, string site, string pageJson,
        IReadOnlyCollection<(string Method, string Url, int? Status, bool? Blocked, double? Started)> handler,
        IReadOnlyCollection<(double Started, TimeSpan Hold)> holds, double? finished = null, string? variant = null,
        IReadOnlyCollection<(string Url, double? Started, double Finished)>? handled = null)
    {
        string path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        JsonNode page = JsonNode.Parse(pageJson)!;
        string run = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual";
        string load = Guid.NewGuid().ToString("N")[..8];
        string test = $"{context.FullyQualifiedTestClassName!.Split('.').Last()}.{context.TestName}{(variant is null ? "" : $"({variant})")}";
        double timeOrigin = (double)page["timeOrigin"]!;
        double loadEventEnd = (double)page["loadEventEnd"]!;
        List<(string Url, double Started, string Status, string Initiator)> pageRequests = page["requests"]!.AsArray()
            .Select(request => (Url: (string)request!["url"]!, Started: (double)request["startTime"]!, Status: request["status"]?.ToString() ?? "", Initiator: (string?)request["initiator"] ?? ""))
            .ToList();
        Func<string, double?, bool?> beforeLoad = StartedBeforeLoad(pageJson);
        List<(string Method, string Url, int? Status, bool? Blocked, double? Started)> seen = handler.Where(request => beforeLoad(request.Url, request.Started) == true).ToList();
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
            finished is double time ? (time - timeOrigin).ToString("F1", CultureInfo.InvariantCulture) : "",
            (string?)page["viewport"] ?? "",
            Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is { } grid ? new Uri(grid).Authority : "",
            Environment.GetEnvironmentVariable("BENCHMARK_LATENCY_MS") ?? "",
        ];
        if (!File.Exists(path)) File.AppendAllText(path, Header + "\n");
        File.AppendAllText(path, string.Join('\t', fields) + "\n");

        string Line(string source, string method, string url, string status, string blocked, string initiator, double? started, bool? beforeLoad, double? handlerFinished = null) =>
            string.Join('\t', run, load, "Dramaturge", test, site, source, method, url, status, blocked, initiator,
                started?.ToString("F1", CultureInfo.InvariantCulture) ?? "", beforeLoad?.ToString().ToLowerInvariant() ?? "",
                handlerFinished?.ToString("F1", CultureInfo.InvariantCulture) ?? "");
        List<(string Url, double? Started, double Finished)> unmatched = [.. handled ?? []];
        double? HandlerFinished(string url, double? started)
        {
            int index = unmatched.FindIndex(entry => entry.Url == url && entry.Started == started);
            if (index < 0) return null;
            double entryFinished = unmatched[index].Finished;
            unmatched.RemoveAt(index);
            return entryFinished - timeOrigin;
        }
        List<string> lines = handler
            .Select(request => Line("handler", request.Method, request.Url, request.Status?.ToString(CultureInfo.InvariantCulture) ?? "", request.Blocked?.ToString().ToLowerInvariant() ?? "", "",
                request.Started - timeOrigin, beforeLoad(request.Url, request.Started), HandlerFinished(request.Url, request.Started)))
            .Concat(pageRequests.Select(request => Line("page", "", request.Url, request.Status, "", request.Initiator, request.Started, request.Started < loadEventEnd)))
            .ToList();
        string requestsPath = Path.ChangeExtension(path, ".requests.tsv");
        if (!File.Exists(requestsPath)) File.AppendAllText(requestsPath, RequestsHeader + "\n");
        File.AppendAllLines(requestsPath, lines);
    }

    public static Func<string, double?, bool?> StartedBeforeLoad(string pageJson)
    {
        JsonNode page = JsonNode.Parse(pageJson)!;
        double timeOrigin = (double)page["timeOrigin"]!;
        double loadEventEnd = (double)page["loadEventEnd"]!;
        List<(string Url, double Started)> requests = page["requests"]!.AsArray().Select(request => (Url: (string)request!["url"]!, Started: (double)request["startTime"]!)).ToList();
        HashSet<string> startedBeforeLoad = requests.Where(request => request.Started < loadEventEnd).Select(request => request.Url).ToHashSet();
        HashSet<string> startedAfterLoad = requests.Where(request => request.Started >= loadEventEnd).Select(request => request.Url).ToHashSet();
        return (url, started) => started is double time ? time - timeOrigin < loadEventEnd
            : startedBeforeLoad.Contains(url) ? true : startedAfterLoad.Contains(url) ? false : null;
    }
}
