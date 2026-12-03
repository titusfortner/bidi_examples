using Microsoft.Playwright;

namespace Playwright.Response;

[TestClass]
public class HeadersTest : BrowserTest
{
    private const string CallCache = "fetch('/cache/60').then(response => response.headers.get('cache-control'))";

    [TestMethod]
    public async Task DisableCaching()
    {
        static async Task NoStore(IRoute route)
        {
            var response = await route.FetchAsync();
            await route.FulfillAsync(new()
            {
                Response = response,
                Headers = new Dictionary<string, string>(response.Headers) { ["cache-control"] = "no-store" },
            });
        }

        await Page.RouteAsync("https://httpbin.org/cache/60", NoStore);

        await Page.GotoAsync("https://httpbin.org/html");
        var cacheControl = await Page.EvaluateAsync<string>(CallCache);

        Assert.AreEqual("no-store", cacheControl);
    }
}
