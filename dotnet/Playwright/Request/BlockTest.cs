using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class BlockTest : BrowserTest
{
    private const string CallHttpbin = "fetch('https://httpbin.org/get').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task BlockHost()
    {
        await Page.RouteAsync("https://httpbin.org/**", route => route.AbortAsync());

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        var result = await Page.EvaluateAsync<string>(CallHttpbin);

        Assert.AreEqual("rejected", result);
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task BlockExtension()
    {
        await Page.RouteAsync("**/*.jpg", route => route.AbortAsync());

        await Page.GotoAsync("https://the-internet.herokuapp.com/hovers");

        Assert.AreEqual(0, await Page.Locator(".figure img").First.EvaluateAsync<int>("image => image.naturalWidth"));
    }

    [TestMethod]
    public async Task BlockResourceType()
    {
        static Task BlockImages(IRoute route) =>
            route.Request.ResourceType == "image" ? route.AbortAsync() : route.FallbackAsync();

        await Page.RouteAsync("**/*", BlockImages);

        await Page.GotoAsync("https://the-internet.herokuapp.com/hovers");

        Assert.AreEqual(0, await Page.Locator(".figure img").First.EvaluateAsync<int>("image => image.naturalWidth"));
    }
}
