using System.Text.Json.Nodes;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockRedirectTest : PageTest
{
    [TestMethod]
    public async Task MockRedirect()
    {
        await Page.RouteAsync("https://example.com/", route => route.FulfillAsync(
            302,
            headers: new Dictionary<string, string> { ["Location"] = "https://httpbin.org/get" }));

        await Page.NavigateAsync("https://example.com/");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("https://httpbin.org/get", (string?)echo["url"]);
    }
}
