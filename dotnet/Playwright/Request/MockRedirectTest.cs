using System.Text.Json;

namespace Playwright.Request;

[TestClass]
public class MockRedirectTest : BrowserTest
{
    [TestMethod]
    public async Task MockRedirect()
    {
        await Page.RouteAsync("https://example.com/", route => route.FulfillAsync(new()
        {
            Status = 302,
            Headers = new Dictionary<string, string> { ["Location"] = "https://httpbin.org/get" },
        }));

        await Page.GotoAsync("https://example.com/");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("https://httpbin.org/get", echo.GetProperty("url").GetString());
    }
}
