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
    public const string Header = "run\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\trequests_seen\trequests_held\thold_ms";

    public static void Append(TestContext context, string site, string timing, int seen, int held, TimeSpan hold)
    {
        var path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        var page = JsonNode.Parse(timing)!;
        var version = typeof(IPage).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version;
        string[] fields =
        [
            Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Playwright", version,
            Environment.GetEnvironmentVariable("BROWSER") ?? "chromium", (string)page["browserVersion"]!,
            $"{context.FullyQualifiedTestClassName!.Split('.').Last()}.{context.TestName}", site,
            ((double)page["domContentLoadedEventEnd"]!).ToString("F1", CultureInfo.InvariantCulture),
            ((double)page["loadEventEnd"]!).ToString("F1", CultureInfo.InvariantCulture),
            seen.ToString(CultureInfo.InvariantCulture), held.ToString(CultureInfo.InvariantCulture),
            hold.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture),
        ];
        if (!File.Exists(path)) File.AppendAllText(path, Header + "\n");
        File.AppendAllText(path, string.Join('\t', fields) + "\n");
    }
}
