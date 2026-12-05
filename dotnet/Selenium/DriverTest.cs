using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Edge;
using OpenQA.Selenium.Firefox;
using OpenQA.Selenium.Remote;

[assembly: Parallelize(Workers = 4, Scope = ExecutionScope.MethodLevel)]

namespace Selenium;

// MSTest has no fixture injection, so this base class starts and quits a new browser for every test.
public abstract class DriverTest
{
    protected WebDriver Driver = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public async Task StartDriver()
    {
        var headless = Environment.GetEnvironmentVariable("HEADED") is null;
        var grid = Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is { } url ? new Uri(url) : null;

        switch (Environment.GetEnvironmentVariable("BROWSER") ?? "chrome")
        {
            case "firefox":
                var firefox = new FirefoxOptions { UseWebSocketUrl = true };
                if (headless) firefox.AddArgument("-headless");
                firefox.SetPreference("devtools.jsonview.enabled", false);
                Driver = grid is null ? new FirefoxDriver(firefox) : new RemoteWebDriver(grid, firefox);
                break;
            case "edge":
                var edge = new EdgeOptions { UseWebSocketUrl = true };
                if (headless) edge.AddArgument("--headless");
                Driver = grid is null ? new EdgeDriver(edge) : new RemoteWebDriver(grid, edge);
                break;
            default:
                var chrome = new ChromeOptions { UseWebSocketUrl = true };
                if (headless) chrome.AddArgument("--headless");
                Driver = grid is null ? new ChromeDriver(chrome) : new RemoteWebDriver(grid, chrome);
                break;
        }

        // Playwright's default viewport, so a page lays out and loads the same in all three projects.
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await context.SetViewportAsync(new() { Viewport = new Viewport(1280, 720) });
    }

    private CancellationTokenSource? navigation;

    // The news page's load event can take longer than the 30 s BiDi command default, and a timed-out load writes no row.
    protected CancellationToken NavigationTimeout => (navigation ??= new CancellationTokenSource(TimeSpan.FromMinutes(2))).Token;

    [TestCleanup]
    public void QuitDriver()
    {
        navigation?.Dispose();
        Driver.Quit();
    }
}

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class SkipBrowserAttribute : ConditionBaseAttribute
{
    private readonly string _browser;

    public SkipBrowserAttribute(string browser, string reason) : base(ConditionMode.Exclude)
    {
        _browser = browser;
        IgnoreMessage = reason;
    }

    public override bool IsConditionMet => (Environment.GetEnvironmentVariable("BROWSER") ?? "chrome") == _browser;

    public override string GroupName => $"SkipBrowser:{_browser}";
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
        string[] fields =
        [
            run, load,
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Selenium", typeof(WebDriver).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0],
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
            string.Join('\t', run, load, "Selenium", test, site, source, method, url, status, blocked, initiator,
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
    }

    public static Func<string, double?, bool?> StartedBeforeLoad(string pageJson)
    {
        var page = JsonNode.Parse(pageJson)!;
        var timeOrigin = (double)page["timeOrigin"]!;
        var loadEventEnd = (double)page["loadEventEnd"]!;
        var requests = page["requests"]!.AsArray().Select(request => (Url: (string)request!["url"]!, Started: (double)request["startTime"]!)).ToList();
        var startedBeforeLoad = requests.Where(request => request.Started < loadEventEnd).Select(request => request.Url).ToHashSet();
        var startedAfterLoad = requests.Where(request => request.Started >= loadEventEnd).Select(request => request.Url).ToHashSet();
        return (url, started) => started is double time ? time - timeOrigin < loadEventEnd
            : startedBeforeLoad.Contains(url) ? true : startedAfterLoad.Contains(url) ? false : null;
    }
}
