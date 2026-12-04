using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Edge;
using OpenQA.Selenium.Firefox;

[assembly: Parallelize(Workers = 4, Scope = ExecutionScope.MethodLevel)]

namespace Selenium;

// MSTest has no fixture injection, so this base class starts and quits a new browser for every test.
public abstract class DriverTest
{
    protected WebDriver Driver = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void StartDriver()
    {
        var headless = Environment.GetEnvironmentVariable("HEADED") is null;

        switch (Environment.GetEnvironmentVariable("BROWSER") ?? "chrome")
        {
            case "firefox":
                var firefox = new FirefoxOptions { UseWebSocketUrl = true };
                if (headless) firefox.AddArgument("-headless");
                firefox.SetPreference("devtools.jsonview.enabled", false);
                Driver = new FirefoxDriver(firefox);
                break;
            case "edge":
                var edge = new EdgeOptions { UseWebSocketUrl = true };
                if (headless) edge.AddArgument("--headless");
                Driver = new EdgeDriver(edge);
                break;
            default:
                var chrome = new ChromeOptions { UseWebSocketUrl = true };
                if (headless) chrome.AddArgument("--headless");
                Driver = new ChromeDriver(chrome);
                break;
        }
    }

    [TestCleanup]
    public void QuitDriver()
    {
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
    public const string Header = "run\ttime\tlibrary\tlibrary_version\tbrowser\tbrowser_version\ttest\tsite\tdom_content_loaded_ms\tload_ms\trequests_seen\trequests_held\thold_ms";

    public static void Append(TestContext context, string site, string timing, int seen, int held, TimeSpan hold)
    {
        var path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        var page = JsonNode.Parse(timing)!;
        var version = typeof(WebDriver).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        string[] fields =
        [
            Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Selenium", version,
            Environment.GetEnvironmentVariable("BROWSER") ?? "chrome", (string)page["browserVersion"]!,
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
