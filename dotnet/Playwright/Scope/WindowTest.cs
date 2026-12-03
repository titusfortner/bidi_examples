using System.Text.Json;

namespace Playwright.Scope;

[TestClass]
public class WindowTest : BrowserTest
{
    [TestMethod]
    public async Task BackgroundTabOnly()
    {
        var second = await Context.NewPageAsync();
        await Page.BringToFrontAsync();
        await second.RouteAsync("https://httpbin.org/headers", route =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } }));

        await Page.GotoAsync("https://httpbin.org/headers");
        var firstEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await second.GotoAsync("https://httpbin.org/headers");
        var secondEcho = JsonElement.Parse(await second.InnerTextAsync("body"));

        Assert.IsFalse(firstEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.AreEqual("1", secondEcho.GetProperty("headers").GetProperty("X-Test").GetString());
    }

    [TestMethod]
    public async Task TabOpenedLater()
    {
        await Context.RouteAsync("https://httpbin.org/headers", route =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } }));

        var newTab = await Context.NewPageAsync();
        await newTab.GotoAsync("https://httpbin.org/headers");
        var echo = JsonElement.Parse(await newTab.InnerTextAsync("body"));

        Assert.AreEqual("1", echo.GetProperty("headers").GetProperty("X-Test").GetString());
    }
}
