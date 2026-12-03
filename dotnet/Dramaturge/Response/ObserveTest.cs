using Dramaturge.MSTest;
using Dramaturge.Network;

namespace DramaturgeExamples.Response;

[TestClass]
public class ObserveTest : PageTest
{
    [TestMethod]
    public async Task StatusAndHeaders()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/response-headers?X-Demo=1");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest response = traffic.Single(request => request.Url == "https://httpbin.org/response-headers?X-Demo=1");

        Assert.AreEqual(200UL, response.ResponseStatusCode);
        Assert.AreEqual("1", response.ResponseHeaders.Single(header => header.Name.Equals("x-demo", StringComparison.OrdinalIgnoreCase)).Value.Value);
    }

    [TestMethod]
    public async Task CollectErrors()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/broken_images");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        List<string> errors = traffic
            .Where(request => request.ResponseStatusCode >= 400)
            .Select(request => $"{request.ResponseStatusCode} {request.Url}")
            .ToList();

        Assert.Contains("404 https://the-internet.herokuapp.com/asdf.jpg", errors);
        Assert.Contains("404 https://the-internet.herokuapp.com/hjkl.jpg", errors);
    }
}
