using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class MockWhenTest : BrowserTest
{
    private const string CallGet = "fetch('/anything').then(response => response.json())";
    private const string CallPost = "fetch('/anything', {method: 'POST'}).then(response => response.json())";
    private const string CallMockQuery = "fetch('/anything?mock=1').then(response => response.json())";
    private const string CallWithHeader = "fetch('/anything', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())";

    [TestMethod]
    public async Task MockGetOnly()
    {
        static Task MockGet(IRoute route) =>
            route.Request.Method == "GET" ? route.FulfillAsync(new() { Json = new { mocked = true } }) : route.FallbackAsync();

        await Page.RouteAsync("https://httpbin.org/anything*", MockGet);

        await Page.GotoAsync("https://httpbin.org/html");
        var first = await Page.EvaluateAsync<JsonElement>(CallGet);
        var second = await Page.EvaluateAsync<JsonElement>(CallPost);

        Assert.IsTrue(first.GetProperty("mocked").GetBoolean());
        Assert.AreEqual("POST", second.GetProperty("method").GetString());
    }

    [TestMethod]
    public async Task MockByQuery()
    {
        static Task MockFlagged(IRoute route) =>
            route.Request.Url.Contains("mock=1") ? route.FulfillAsync(new() { Json = new { mocked = true } }) : route.FallbackAsync();

        await Page.RouteAsync("https://httpbin.org/anything*", MockFlagged);

        await Page.GotoAsync("https://httpbin.org/html");
        var first = await Page.EvaluateAsync<JsonElement>(CallMockQuery);
        var second = await Page.EvaluateAsync<JsonElement>(CallGet);

        Assert.IsTrue(first.GetProperty("mocked").GetBoolean());
        Assert.IsTrue(second.TryGetProperty("url", out _));
    }

    [TestMethod]
    public async Task MockByHeader()
    {
        static Task MockVersioned(IRoute route) =>
            route.Request.Headers.GetValueOrDefault("x-app-version") == "1.0"
                ? route.FulfillAsync(new() { Json = new { mocked = true } })
                : route.FallbackAsync();

        await Page.RouteAsync("https://httpbin.org/anything*", MockVersioned);

        await Page.GotoAsync("https://httpbin.org/html");
        var first = await Page.EvaluateAsync<JsonElement>(CallWithHeader);
        var second = await Page.EvaluateAsync<JsonElement>(CallGet);

        Assert.IsTrue(first.GetProperty("mocked").GetBoolean());
        Assert.IsTrue(second.TryGetProperty("url", out _));
    }
}
