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
        BrowserLauncherBuilder launcher = BrowserLauncher.Configure(browser)
            .WithHeadlessOption(Environment.GetEnvironmentVariable("HEADED") is null);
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
        group = await BrowserGroup.LaunchAsync(BrowserFromEnvironment.CreateLauncher());
        Browser = await group.CreateBrowserAsync();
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
    public const string Header = "run\tload\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\tpage_requests\trequests_seen\trequests_held\thold_ms";

    public const string RequestsHeader = "run\tload\tlibrary\ttest\tsite\tsource\tmethod\turl\tstatus\tblocked\tinitiator";

    public static void Append(TestContext context, string site, string pageJson, IReadOnlyCollection<(string Method, string Url, int? Status, bool? Blocked)> handler, TimeSpan hold)
    {
        string path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        JsonNode page = JsonNode.Parse(pageJson)!;
        string run = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual";
        string load = Guid.NewGuid().ToString("N")[..8];
        string test = $"{context.FullyQualifiedTestClassName!.Split('.').Last()}.{context.TestName}";
        JsonArray pageRequests = page["requests"]!.AsArray();
        string[] fields =
        [
            run, load,
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Dramaturge", typeof(Page).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0],
            Environment.GetEnvironmentVariable("BROWSER") ?? "chrome", (string)page["browserVersion"]!,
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

        string requestsPath = Path.ChangeExtension(path, ".requests.tsv");
        List<string> lines = handler.Select(request => string.Join('\t', run, load, "Dramaturge", test, site, "handler", request.Method, request.Url, request.Status?.ToString(CultureInfo.InvariantCulture) ?? "", request.Blocked?.ToString().ToLowerInvariant() ?? "", ""))
            .Concat(pageRequests.Select(request => string.Join('\t', run, load, "Dramaturge", test, site, "page", "", (string)request!["url"]!, request["status"]?.ToString() ?? "", "", (string?)request["initiator"] ?? "")))
            .ToList();
        if (!File.Exists(requestsPath)) File.AppendAllText(requestsPath, RequestsHeader + "\n");
        File.AppendAllLines(requestsPath, lines);
    }
}
