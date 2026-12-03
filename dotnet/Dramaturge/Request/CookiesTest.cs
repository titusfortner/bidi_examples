using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Request;

[TestClass]
public class CookiesTest : PageTest
{
    [TestMethod]
    public async Task AddCookie()
    {
        await Page.RouteAsync("https://httpbin.org/cookies", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["Cookie"] = "flavor=mint";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        await Page.NavigateAsync("https://httpbin.org/cookies");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("""{"flavor":"mint"}""", echo["cookies"]!.ToJsonString());
    }

    [TestMethod]
    public async Task DropCookie()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") is null or "chrome")
        {
            Assert.Inconclusive("Chrome attaches the jar's cookies after the route, so a Cookie header removed there is sent anyway");
        }

        await Page.NavigateAsync("https://httpbin.org/cookies/set?flavor=vanilla");
        await Page.RouteAsync("https://httpbin.org/cookies", route => route.ContinueAsync(new RouteOverrides
        {
            Headers = route.Request.Headers
                .Where(header => !header.Name.Equals("Cookie", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(header => header.Name, header => header.Value.Value),
        }));

        await Page.NavigateAsync("https://httpbin.org/cookies");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("{}", echo["cookies"]!.ToJsonString());
    }
}
