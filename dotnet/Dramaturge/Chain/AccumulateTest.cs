using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Chain;

// ContinueAsync sends the request at once, so the older route never runs and the changes do not accumulate.
[TestClass]
public class AccumulateTest : PageTest
{
    [TestMethod]
    public async Task MutationsAccumulate()
    {
        await Page.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-First"] = "1";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });
        await Page.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-Second"] = "2";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        await Page.NavigateAsync("https://httpbin.org/headers");
        JsonNode headers = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!["headers"]!;

        Assert.AreEqual("2", (string?)headers["X-Second"]);
        Assert.IsNull(headers["X-First"]);
    }
}
