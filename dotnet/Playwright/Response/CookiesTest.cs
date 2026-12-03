using System.Text.Json;

namespace Playwright.Response;

[TestClass]
public class CookiesTest : BrowserTest
{
    private const string CallGet = "fetch('/get').then(response => response.status)";

    [TestMethod]
    public async Task MockSetsCookie()
    {
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(new()
        {
            Json = new { },
            Headers = new Dictionary<string, string> { ["Set-Cookie"] = "flavor=mocked; Path=/" },
        }));

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.EvaluateAsync(CallGet);
        await Page.GotoAsync("https://httpbin.org/cookies");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.AreEqual("mocked", echo.GetProperty("cookies").GetProperty("flavor").GetString());
    }
}
