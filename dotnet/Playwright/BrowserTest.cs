using Microsoft.Playwright;

namespace Playwright;

public abstract class BrowserTest
{
    private IPlaywright playwright = null!;
    protected IBrowser Browser { get; private set; } = null!;
    protected IBrowserContext Context { get; private set; } = null!;
    protected IPage Page { get; private set; } = null!;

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
