using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class LogTest : PageTest
{
    [TestMethod]
    public async Task LogRequests()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
        IReadOnlyList<NetworkRequest> log = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        List<string> urls = log.Select(request => request.Url).ToList();

        Assert.Contains("https://demo.playwright.dev/api-mocking/", urls);
        Assert.Contains("https://demo.playwright.dev/api-mocking/api/v1/fruits", urls);
    }
}
