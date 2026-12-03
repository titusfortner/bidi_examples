using System.Text.Json;

namespace Playwright.Request;

[TestClass]
public class MockCorsTest : BrowserTest
{
    private const string CallHttpbin = "fetch('https://httpbin.org/get').then(response => response.json(), () => 'rejected')";

    [TestMethod]
    public async Task MockWithCorsHeaders()
    {
        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(new()
        {
            Json = new { mocked = true },
            Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*" },
        }));

        var result = await Page.EvaluateAsync<JsonElement>(CallHttpbin);

        Assert.IsTrue(result.GetProperty("mocked").GetBoolean());
    }

    [TestMethod]
    public async Task MockWithoutCorsHeaders()
    {
        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(new() { Json = new { mocked = true } }));

        var result = await Page.EvaluateAsync<JsonElement>(CallHttpbin);

        Assert.IsTrue(result.GetProperty("mocked").GetBoolean());
    }
}
