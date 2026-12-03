using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class CookiesTest : BrowserTest
{
    [TestMethod]
    public async Task AddCookie()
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
    public async Task DropCookie()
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
