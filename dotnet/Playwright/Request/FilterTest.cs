using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class FilterTest : BrowserTest
{
    private static Task AddTestHeader(IRoute route) =>
        route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } });

    [TestMethod]
    public async Task OneUrl()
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
    public async Task SeveralUrls()
    {
        await Page.RouteAsync("https://httpbin.org/{headers,get}", AddTestHeader);

        await Page.GotoAsync("https://httpbin.org/headers");
        var headersEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/get");
        var getEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/anything");
        var anythingEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(headersEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsTrue(getEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsFalse(anythingEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }

    [TestMethod]
    public async Task WholeHost()
    {
        await Page.RouteAsync("https://httpbin.org/**", AddTestHeader);

        await Page.GotoAsync("https://httpbin.org/headers");
        var headersEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/get");
        var getEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(headersEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsTrue(getEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }

    [TestMethod]
    public async Task PathPrefix()
    {
        await Page.RouteAsync("https://httpbin.org/anything/api/**", AddTestHeader);

        await Page.GotoAsync("https://httpbin.org/anything/api/users");
        var apiEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));
        await Page.GotoAsync("https://httpbin.org/anything/other");
        var otherEcho = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(apiEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
        Assert.IsFalse(otherEcho.GetProperty("headers").TryGetProperty("X-Test", out _));
    }
}
