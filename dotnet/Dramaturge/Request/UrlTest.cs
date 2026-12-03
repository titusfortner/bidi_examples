using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Request;

[TestClass]
public class UrlTest : PageTest
{
    [TestMethod]
    public async Task RewriteHost()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") == "firefox")
        {
            Assert.Inconclusive("Firefox does not load a navigation a route sent to another host; the tab is left on a page scripts cannot run in");
        }

        await Page.RouteAsync("https://example.com/anything", route => route.ContinueAsync(new RouteOverrides { Url = "https://httpbin.org/anything" }));

        await Page.NavigateAsync("https://example.com/anything");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.IsNotNull(echo["headers"]);
    }

    [TestMethod]
    public async Task AddQueryParameter()
    {
        await Page.RouteAsync("https://httpbin.org/anything", route => route.ContinueAsync(new RouteOverrides { Url = route.Request.Url + "?debug=1" }));

        await Page.NavigateAsync("https://httpbin.org/anything");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("""{"debug":"1"}""", echo["args"]!.ToJsonString());
    }
}
