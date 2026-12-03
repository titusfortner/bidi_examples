using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class MockResourceTest : BrowserTest
{
    private static readonly string LogoFile = Path.Combine(AppContext.BaseDirectory, "cases", "fixtures", "logo.svg");

    [TestMethod]
    public async Task MockStylesheet()
    {
        await Page.RouteAsync("**/*.css", route => route.FulfillAsync(new()
        {
            Body = "body { background-color: rgb(255, 0, 0) !important; }",
            ContentType = "text/css",
        }));

        await Page.GotoAsync("https://the-internet.herokuapp.com/hovers");

        Assert.AreEqual("rgb(255, 0, 0)", await Page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor"));
    }

    [TestMethod]
    public async Task MockScript()
    {
        await Page.RouteAsync("**/*.js", route => route.FulfillAsync(new()
        {
            Body = "document.getElementById('root').textContent = 'mocked script';",
            ContentType = "text/javascript",
        }));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locator("#root")).ToHaveTextAsync("mocked script");
    }

    [TestMethod]
    public async Task MockImage()
    {
        await Page.RouteAsync("**/*.jpg", route => route.FulfillAsync(new() { Path = LogoFile, ContentType = "image/svg+xml" }));

        await Page.GotoAsync("https://the-internet.herokuapp.com/hovers");

        Assert.AreEqual(40, await Page.Locator(".figure img").First.EvaluateAsync<int>("image => image.naturalWidth"));
    }

    [TestMethod]
    public async Task MockDocument()
    {
        await Page.RouteAsync("https://example.com/", route =>
            route.FulfillAsync(new() { Body = "<h1>Mocked Page</h1>", ContentType = "text/html" }));

        await Page.GotoAsync("https://example.com/");

        Assert.AreEqual("Mocked Page", await Page.InnerTextAsync("h1"));
    }
}
