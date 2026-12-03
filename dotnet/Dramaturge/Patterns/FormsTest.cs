using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Patterns;

[TestClass]
public class FormsTest : PageTest
{
    private static Task AddTestHeader(Route route)
    {
        Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
        headers["X-Test"] = "1";
        return route.ContinueAsync(new RouteOverrides { Headers = headers });
    }

    [TestMethod]
    public async Task StringPattern()
    {
        await Page.RouteAsync("https://httpbin.org/headers", AddTestHeader);

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNotNull(headersEcho["headers"]!["X-Test"]);
        Assert.IsNull(getEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task ComponentPattern()
    {
        await Page.RouteAsync(request => true, AddTestHeader, new UrlPatternPattern { HostName = "httpbin.org", PathName = "/get" });

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNotNull(getEcho["headers"]!["X-Test"]);
        Assert.IsNull(headersEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task NarrowInCallable()
    {
        await Page.RouteAsync(
            request => true,
            route => route.Request.Url.EndsWith("/get") ? AddTestHeader(route) : Task.CompletedTask,
            new UrlPatternPattern { HostName = "httpbin.org" });

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNotNull(getEcho["headers"]!["X-Test"]);
        Assert.IsNull(headersEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task GlobForwarded()
    {
        await Page.RouteAsync("https://httpbin.org/*", AddTestHeader);

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNull(headersEcho["headers"]!["X-Test"]);
        Assert.IsNull(getEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task InvalidPattern()
    {
        await Assert.ThrowsAsync<Exception>(() => Page.RouteAsync(request => true, AddTestHeader, new UrlPatternString("http://[not a url")));
    }
}
