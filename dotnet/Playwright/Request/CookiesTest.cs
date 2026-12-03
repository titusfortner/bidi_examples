using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class CookiesTest : BrowserTest
{
    [TestMethod]
    public async Task AddCookie()
    {
        await Page.RouteAsync("https://httpbin.org/cookies", route =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["cookie"] = "flavor=mint" } }));

        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("{}"), echo.GetProperty("cookies")));
    }

    [TestMethod]
    public async Task DropCookie()
    {
        static Task DropCookie(IRoute route) =>
            route.ContinueAsync(new() { Headers = route.Request.Headers.Where(header => header.Key != "cookie") });

        await Page.GotoAsync("https://httpbin.org/cookies/set?flavor=vanilla");
        await Page.RouteAsync("https://httpbin.org/cookies", DropCookie);

        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"flavor": "vanilla"}"""), echo.GetProperty("cookies")));
    }

    [TestMethod]
    public async Task AddCookieThroughContext()
    {
        await Context.AddCookiesAsync([new() { Name = "flavor", Value = "mint", Url = "https://httpbin.org/cookies" }]);

        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"flavor": "mint"}"""), echo.GetProperty("cookies")));
    }

    [TestMethod]
    public async Task DropCookieThroughContext()
    {
        await Page.GotoAsync("https://httpbin.org/cookies/set?flavor=vanilla");
        await Context.ClearCookiesAsync(new() { Name = "flavor" });

        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("{}"), echo.GetProperty("cookies")));
    }

    [TestMethod]
    public async Task AddCookieInHandler()
    {
        async Task AddCookie(IRoute route)
        {
            await Context.AddCookiesAsync([new() { Name = "flavor", Value = "mint", Url = "https://httpbin.org/cookies" }]);
            await route.ContinueAsync();
        }

        await Page.RouteAsync("https://httpbin.org/cookies", AddCookie);

        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"flavor": "mint"}"""), echo.GetProperty("cookies")));
    }

    [TestMethod]
    public async Task DropCookieInHandler()
    {
        async Task DropCookie(IRoute route)
        {
            await Context.ClearCookiesAsync(new() { Name = "flavor" });
            await route.ContinueAsync();
        }

        await Page.GotoAsync("https://httpbin.org/cookies/set?flavor=vanilla");
        await Page.RouteAsync("https://httpbin.org/cookies", DropCookie);

        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("{}"), echo.GetProperty("cookies")));
    }
}
