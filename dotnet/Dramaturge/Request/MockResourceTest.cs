using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockResourceTest : PageTest
{
    private static readonly string LogoFile = Path.Combine(AppContext.BaseDirectory, "fixtures", "logo.svg");

    [TestMethod]
    public async Task MockStylesheet()
    {
        await Page.RouteAsync(request => new Uri(request.Url).AbsolutePath.EndsWith(".css"), route => route.FulfillAsync(
            200,
            "body { background-color: rgb(255, 0, 0) !important; }",
            new Dictionary<string, string> { ["Content-Type"] = "text/css" }));

        await Page.NavigateAsync("https://the-internet.herokuapp.com/hovers");
        string color = await Page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor");

        Assert.AreEqual("rgb(255, 0, 0)", color);
    }

    [TestMethod]
    public async Task MockScript()
    {
        await Page.RouteAsync(request => new Uri(request.Url).AbsolutePath.EndsWith(".js"), route => route.FulfillAsync(
            200,
            "document.getElementById('root').textContent = 'mocked script';",
            new Dictionary<string, string> { ["Content-Type"] = "text/javascript" }));

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locate(new CssLocator("#root"))).ToHaveTextAsync("mocked script");
    }

    [TestMethod]
    public async Task MockImage()
    {
        await Page.RouteAsync(request => new Uri(request.Url).AbsolutePath.EndsWith(".jpg"), route => route.FulfillAsync(
            200,
            File.ReadAllBytes(LogoFile),
            new Dictionary<string, string> { ["Content-Type"] = "image/svg+xml" }));

        await Page.NavigateAsync("https://the-internet.herokuapp.com/hovers");
        int width = await Page.Locate(new CssLocator(".figure img")).First().EvaluateAsync<int>("image => image.naturalWidth");

        Assert.AreEqual(40, width);
    }

    [TestMethod]
    public async Task MockDocument()
    {
        await Page.RouteAsync("https://example.com/", route => route.FulfillAsync(
            200,
            "<h1>Mocked Page</h1>",
            new Dictionary<string, string> { ["Content-Type"] = "text/html" }));

        await Page.NavigateAsync("https://example.com/");

        await Expect(Page.Locate(new CssLocator("h1"))).ToHaveTextAsync("Mocked Page");
    }
}
