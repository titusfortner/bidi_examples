using System.Globalization;
using System.Reflection;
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
        playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        var browserType = Environment.GetEnvironmentVariable("BROWSER") ?? "chromium";
        Browser = await playwright[browserType].LaunchAsync(new()
        {
            Headless = Environment.GetEnvironmentVariable("HEADED") is null,
            FirefoxUserPrefs = new Dictionary<string, object> { ["devtools.jsonview.enabled"] = false },
        });
        Context = await Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 720 } });
        // The news page's load event can take longer than the 30 s default, and a timed-out load writes no row.
        Context.SetDefaultNavigationTimeout(120_000);
        Page = await Context.NewPageAsync();
    }

    [TestCleanup]
    public async Task StopBrowser()
    {
        await Browser.CloseAsync();
        playwright.Dispose();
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
            finished is double time ? (time - timeOrigin).ToString("F1", CultureInfo.InvariantCulture) : "",
            (string?)page["viewport"] ?? "",
            Environment.GetEnvironmentVariable("SELENIUM_REMOTE_URL") is { } grid ? new Uri(grid).Authority : "",
            Environment.GetEnvironmentVariable("BENCHMARK_LATENCY_MS") ?? "",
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
