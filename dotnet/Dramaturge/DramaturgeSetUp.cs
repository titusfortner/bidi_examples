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
