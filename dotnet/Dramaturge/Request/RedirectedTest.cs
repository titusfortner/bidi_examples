using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Request;

[TestClass]
public class RedirectedTest : PageTest
{
    [TestMethod]
    public async Task HandlerSeesEachHop()
    {
        ConcurrentQueue<string> urls = new();
        await Page.RouteAsync(request => request.Destination == "document", route =>
        {
            urls.Enqueue(route.Request.Url);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://httpbin.org/redirect/2");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("https://httpbin.org/get", (string?)echo["url"]);
        CollectionAssert.AreEqual(
            new[] { "https://httpbin.org/redirect/2", "https://httpbin.org/relative-redirect/1", "https://httpbin.org/get" },
            urls.ToArray());
    }

    [TestMethod]
    public async Task ChangesCarryOver()
    {
        await Page.RouteAsync("https://httpbin.org/redirect/2", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-Test"] = "1";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        await Page.NavigateAsync("https://httpbin.org/redirect/2");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNull(echo["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task RedirectChain()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/redirect/2");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        string[] chain = traffic
            .Where(request => request.NavigationId is not null)
            .Select(request => $"{request.ResponseStatusCode} {request.Url}")
            .ToArray();

        CollectionAssert.AreEqual(
            new[] { "302 https://httpbin.org/redirect/2", "302 https://httpbin.org/relative-redirect/1", "200 https://httpbin.org/get" },
            chain);
    }
}
