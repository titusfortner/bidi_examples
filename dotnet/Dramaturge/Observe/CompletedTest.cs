using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Observe;

[TestClass]
public class CompletedTest : PageTest
{
    [TestMethod]
    public async Task ExchangeLog()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        List<string> log = traffic.Select(request => $"{request.Method} {request.Url} {request.ResponseStatusCode}").ToList();

        Assert.Contains("GET https://demo.playwright.dev/api-mocking/ 200", log);
        Assert.Contains("GET https://demo.playwright.dev/api-mocking/api/v1/fruits 200", log);
    }
}
