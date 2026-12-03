using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Scope;

[TestClass]
public class WindowTest : PageTest
{
    [TestMethod]
    public async Task BackgroundTabOnly()
    {
        Page second = await Browser.NewPageAsync();
        await Page.BringToFrontAsync();
        await second.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-Test"] = "1";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode firstEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;
        await second.NavigateAsync("https://httpbin.org/headers");
        JsonNode secondEcho = JsonNode.Parse(await second.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNull(firstEcho["headers"]!["X-Test"]);
        Assert.AreEqual("1", (string?)secondEcho["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task TabOpenedLater()
    {
        await Browser.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-Test"] = "1";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        Page newTab = await Browser.NewPageAsync();
        await newTab.NavigateAsync("https://httpbin.org/headers");
        JsonNode echo = JsonNode.Parse(await newTab.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("1", (string?)echo["headers"]!["X-Test"]);
    }
}
