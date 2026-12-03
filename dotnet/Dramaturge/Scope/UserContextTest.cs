using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Scope;

[TestClass]
public class UserContextTest : PageTest
{
    [TestMethod]
    public async Task UserContextOnly()
    {
        Browser userContext = await NewBrowserAsync();
        await userContext.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-Test"] = "1";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        Page newTab = await userContext.NewPageAsync();
        await newTab.NavigateAsync("https://httpbin.org/headers");
        JsonNode newEcho = JsonNode.Parse(await newTab.Locate(new CssLocator("body")).InnerTextAsync())!;
        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode originalEcho = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("1", (string?)newEcho["headers"]!["X-Test"]);
        Assert.IsNull(originalEcho["headers"]!["X-Test"]);
    }
}
