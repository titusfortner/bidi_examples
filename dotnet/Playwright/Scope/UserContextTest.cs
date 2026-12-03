using System.Text.Json;

namespace Playwright.Scope;

[TestClass]
public class UserContextTest : BrowserTest
{
    [TestMethod]
    public async Task UserContextOnly()
    {
        var userContext = await Browser.NewContextAsync();
        await userContext.RouteAsync("https://httpbin.org/headers", route =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } }));

        var newTab = await userContext.NewPageAsync();
        await newTab.GotoAsync("https://httpbin.org/headers");
        var newEcho = JsonElement.Parse(await newTab.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/headers");
        var originalEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("1", newEcho.GetProperty("headers").GetProperty("X-Test").GetString());
        Assert.IsFalse(originalEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }
}
