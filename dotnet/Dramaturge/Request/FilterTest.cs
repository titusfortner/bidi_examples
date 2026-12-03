using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Request;

[TestClass]
public class FilterTest : PageTest
{
    private static Task AddTestHeader(Route route)
    {
        Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
        headers["X-Test"] = "1";
        return route.ContinueAsync(new RouteOverrides { Headers = headers });
    }

    [TestMethod]
    public async Task OneUrl()
    {
        await Page.RouteAsync("https://httpbin.org/headers", AddTestHeader);

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("1", (string?)headersEcho["headers"]!["X-Test"]);
        Assert.IsNull(getEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task SeveralUrls()
    {
        await Page.RouteAsync(request => request.Url is "https://httpbin.org/headers" or "https://httpbin.org/get", AddTestHeader);

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/anything");
        JsonNode anythingEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("1", (string?)headersEcho["headers"]!["X-Test"]);
        Assert.AreEqual("1", (string?)getEcho["headers"]!["X-Test"]);
        Assert.IsNull(anythingEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task WholeHost()
    {
        await Page.RouteAsync(new Regex("^https://httpbin\\.org/"), AddTestHeader);

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/get");
        JsonNode getEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("1", (string?)headersEcho["headers"]!["X-Test"]);
        Assert.AreEqual("1", (string?)getEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task PathPrefix()
    {
        await Page.RouteAsync(request => request.Url.StartsWith("https://httpbin.org/anything/api/"), AddTestHeader);

        await Page.NavigateAsync("https://httpbin.org/anything/api/users");
        JsonNode usersEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/anything/other");
        JsonNode otherEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("1", (string?)usersEcho["headers"]!["X-Test"]);
        Assert.IsNull(otherEcho["headers"]!["X-Test"]);
    }
}
