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
    protected override BrowserLauncherBuilder ConfigureLauncher(BrowserLauncherBuilder builder)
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
        string path = Environment.GetEnvironmentVariable("BENCHMARK")!;
        JsonNode page = JsonNode.Parse(timing)!;
        string version = typeof(Page).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        string[] fields =
        [
            Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            "Dramaturge", version,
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
