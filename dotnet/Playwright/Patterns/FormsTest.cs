using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Patterns;

[TestClass]
public class FormsTest : BrowserTest
{
    private static Task AddTestHeader(IRoute route) =>
        route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } });

    [TestMethod]
    public async Task StringPattern()
    {
        await Page.RouteAsync("https://httpbin.org/headers", AddTestHeader);

        await Page.GotoAsync("https://httpbin.org/headers");
        var headersEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/get");
        var getEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(headersEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsFalse(getEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }

    [TestMethod]
    public async Task ComponentPattern()
    {
        static bool HttpbinGet(string url)
        {
            var parts = new Uri(url);
            return parts.Host == "httpbin.org" && parts.AbsolutePath == "/get";
        }

        await Page.RouteAsync(HttpbinGet, AddTestHeader);

        await Page.GotoAsync("https://httpbin.org/headers");
        var headersEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/get");
        var getEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(getEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsFalse(headersEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }

    [TestMethod]
    public async Task NarrowInCallable()
    {
        static Task AddOnGet(IRoute route) =>
            route.Request.Url.EndsWith("/get") ? AddTestHeader(route) : route.FallbackAsync();

        await Page.RouteAsync("https://httpbin.org/**", AddOnGet);

        await Page.GotoAsync("https://httpbin.org/headers");
        var headersEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/get");
        var getEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(getEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsFalse(headersEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }

    [TestMethod]
    public async Task GlobForwarded()
    {
        await Page.RouteAsync("https://httpbin.org/*", AddTestHeader);

        await Page.GotoAsync("https://httpbin.org/headers");
        var headersEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/get");
        var getEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(headersEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsTrue(getEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }

    [TestMethod]
    public async Task InvalidPattern()
    {
        var matched = new List<string>();

        async Task Record(IRoute route)
        {
            matched.Add(route.Request.Url);
            await route.ContinueAsync();
        }

        await Page.RouteAsync("http://[not a url", Record);

        await Page.GotoAsync("https://httpbin.org/html");

        Assert.IsEmpty(matched);
    }
}
