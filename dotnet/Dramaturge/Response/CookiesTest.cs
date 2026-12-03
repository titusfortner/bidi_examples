using System.Text.Json.Nodes;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Response;

[TestClass]
public class CookiesTest : PageTest
{
    private const string CallGet = "() => fetch('/get').then(response => response.status)";

    [TestMethod]
    public async Task MockSetsCookie()
    {
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(
            200,
            "{}",
            new Dictionary<string, string> { ["Content-Type"] = "application/json", ["Set-Cookie"] = "flavor=mocked; Path=/" }));

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<int>(CallGet);
        await Page.NavigateAsync("https://httpbin.org/cookies");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("mocked", (string?)echo["cookies"]!["flavor"]);
    }
}
