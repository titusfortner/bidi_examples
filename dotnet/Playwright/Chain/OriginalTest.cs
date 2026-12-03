using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Chain;

[TestClass]
public class OriginalTest : BrowserTest
{
    [TestMethod]
    public async Task OriginalRequest()
    {
        string? current = null;

        async Task Record(IRoute route)
        {
            current = route.Request.Headers.GetValueOrDefault("x-test");
            await route.FallbackAsync();
        }

        await Page.RouteAsync("https://httpbin.org/headers", Record);
        await Page.RouteAsync("https://httpbin.org/headers", route =>
            route.FallbackAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } }));

        await Page.GotoAsync("https://httpbin.org/headers");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("1", current);
        Assert.AreEqual("1", echo.GetProperty("headers").GetProperty("X-Test").GetString());
    }
}
