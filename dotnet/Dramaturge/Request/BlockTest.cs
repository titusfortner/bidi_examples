using System.Text.RegularExpressions;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class BlockTest : PageTest
{
    private const string CallHttpbin = "() => fetch('https://httpbin.org/get').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task BlockHost()
    {
        await Page.RouteAsync(new Regex("^https://httpbin\\.org/"), route => route.AbortAsync());

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        string result = await Page.EvaluateAsync<string>(CallHttpbin);

        Assert.AreEqual("rejected", result);
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
    }

    [TestMethod]
    public async Task BlockExtension()
    {
        await Page.RouteAsync(request => new Uri(request.Url).AbsolutePath.EndsWith(".jpg"), route => route.AbortAsync());

        await Page.NavigateAsync("https://the-internet.herokuapp.com/hovers");
        int width = await Page.Locate(new CssLocator(".figure img")).First().EvaluateAsync<int>("image => image.naturalWidth");

        Assert.AreEqual(0, width);
    }

    [TestMethod]
    public async Task BlockResourceType()
    {
        await Page.RouteAsync(request => request.Destination == "image", route => route.AbortAsync());

        await Page.NavigateAsync("https://the-internet.herokuapp.com/hovers");
        int width = await Page.Locate(new CssLocator(".figure img")).First().EvaluateAsync<int>("image => image.naturalWidth");

        Assert.AreEqual(0, width);
    }
}
