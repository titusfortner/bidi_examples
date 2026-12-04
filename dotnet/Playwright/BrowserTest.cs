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
        Context = await Browser.NewContextAsync();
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
    public const string Header = "run\tload\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\tpage_requests\trequests_seen\trequests_held\thold_ms";

    public const string RequestsHeader = "run\tload\tlibrary\ttest\tsite\tsource\tmethod\turl\tstatus\tblocked\tinitiator";

    public static void Append(TestContext context, string site, string pageJson, IReadOnlyCollection<(string Method, string Url, int? Status, bool? Blocked)> handler, TimeSpan hold)
    {
        var path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        var page = JsonNode.Parse(pageJson)!;
        var run = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual";
        var load = Guid.NewGuid().ToString("N")[..8];
        var test = $"{context.FullyQualifiedTestClassName!.Split('.').Last()}.{context.TestName}";
        var pageRequests = page["requests"]!.AsArray();
        string[] fields =
        [
            run, load,
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Playwright", typeof(IPage).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version,
            Environment.GetEnvironmentVariable("BROWSER") ?? "chromium", (string)page["browserVersion"]!,
            test, site,
            ((double)page["domContentLoadedEventEnd"]!).ToString("F1", CultureInfo.InvariantCulture),
            ((double)page["loadEventEnd"]!).ToString("F1", CultureInfo.InvariantCulture),
            pageRequests.Count.ToString(CultureInfo.InvariantCulture),
            handler.Count.ToString(CultureInfo.InvariantCulture),
            handler.Count(request => request.Blocked == true).ToString(CultureInfo.InvariantCulture),
            hold.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture),
        ];
        if (!File.Exists(path)) File.AppendAllText(path, Header + "\n");
        File.AppendAllText(path, string.Join('\t', fields) + "\n");

        var requestsPath = Path.ChangeExtension(path, ".requests.tsv");
        var lines = handler.Select(request => string.Join('\t', run, load, "Playwright", test, site, "handler", request.Method, request.Url, request.Status?.ToString(CultureInfo.InvariantCulture) ?? "", request.Blocked?.ToString().ToLowerInvariant() ?? "", ""))
            .Concat(pageRequests.Select(request => string.Join('\t', run, load, "Playwright", test, site, "page", "", (string)request!["url"]!, request["status"]?.ToString() ?? "", "", (string?)request["initiator"] ?? "")))
            .ToList();
        if (!File.Exists(requestsPath)) File.AppendAllText(requestsPath, RequestsHeader + "\n");
        File.AppendAllLines(requestsPath, lines);
    }
}
