using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class RedirectedTest : BrowserTest
{
    [TestMethod]
    public async Task HandlerSeesEachHop()
    {
        var urls = new List<string>();

        async Task Record(IRoute route)
        {
            urls.Add(route.Request.Url);
            await route.FallbackAsync();
        }

        await Page.RouteAsync("https://httpbin.org/**", Record);

        await Page.GotoAsync("https://httpbin.org/redirect/2");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("https://httpbin.org/get", echo.GetProperty("url").GetString());
        CollectionAssert.AreEqual(new[] { "https://httpbin.org/redirect/2" }, urls);
    }

    [TestMethod]
    public async Task ChangesCarryOver()
    {
        await Page.RouteAsync("https://httpbin.org/redirect/2", route =>
            route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-test"] = "1" } }));

        await Page.GotoAsync("https://httpbin.org/redirect/2");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("1", echo.GetProperty("headers").GetProperty("X-Test").GetString());
    }

    [TestMethod]
    public async Task RedirectChain()
    {
        var chain = new List<(int, string)>();
        Page.Response += (_, response) =>
        {
            if (response.Request.ResourceType == "document")
            {
                chain.Add((response.Status, response.Url));
            }
        };

        await Page.GotoAsync("https://httpbin.org/redirect/2");

        CollectionAssert.AreEqual(
            new[]
            {
                (302, "https://httpbin.org/redirect/2"),
                (302, "https://httpbin.org/relative-redirect/1"),
                (200, "https://httpbin.org/get"),
            },
            chain);
    }
}
