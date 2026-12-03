using System.Text.Json;

namespace Playwright.Chain;

[TestClass]
public class AccumulateTest : BrowserTest
{
    [TestMethod]
    public async Task MutationsAccumulate()
    {
        await Page.RouteAsync("https://httpbin.org/headers", route =>
            route.FallbackAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-first"] = "1" } }));
        await Page.RouteAsync("https://httpbin.org/headers", route =>
            route.FallbackAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-second"] = "2" } }));

        await Page.GotoAsync("https://httpbin.org/headers");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("1", echo.GetProperty("headers").GetProperty("X-First").GetString());
        Assert.AreEqual("2", echo.GetProperty("headers").GetProperty("X-Second").GetString());
    }
}
