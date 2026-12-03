using System.Text.Json;

namespace Playwright.Request;

[TestClass]
public class UrlTest : BrowserTest
{
    [TestMethod]
    public async Task RewriteHost()
    {
        await Page.RouteAsync("https://example.com/anything", route =>
            route.ContinueAsync(new() { Url = "https://httpbin.org/anything" }));

        await Page.GotoAsync("https://example.com/anything");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(echo.TryGetProperty("headers", out _));
    }

    [TestMethod]
    public async Task AddQueryParameter()
    {
        await Page.RouteAsync("https://httpbin.org/anything", route =>
            route.ContinueAsync(new() { Url = route.Request.Url + "?debug=1" }));

        await Page.GotoAsync("https://httpbin.org/anything");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"debug": "1"}"""), echo.GetProperty("args")));
    }
}
