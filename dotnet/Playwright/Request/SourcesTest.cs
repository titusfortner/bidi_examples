using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class SourcesTest : BrowserTest
{
    private const string CallDataUrl = "fetch('data:text/plain,hello').then(response => response.text())";

    [TestMethod]
    public async Task Iframe()
    {
        var urls = new List<string>();

        async Task Record(IRoute route)
        {
            urls.Add(route.Request.Url);
            await route.FallbackAsync();
        }

        await Context.RouteAsync("**/*", Record);

        await Page.GotoAsync("https://the-internet.herokuapp.com/nested_frames");

        Assert.Contains("https://the-internet.herokuapp.com/frame_top", urls);
        Assert.Contains("https://the-internet.herokuapp.com/frame_left", urls);
    }

    [TestMethod]
    public async Task Popup()
    {
        var urls = new List<string>();

        async Task Record(IRoute route)
        {
            urls.Add(route.Request.Url);
            await route.FallbackAsync();
        }

        await Context.RouteAsync("**/*", Record);

        await Page.GotoAsync("https://the-internet.herokuapp.com/windows");
        var popup = await Context.RunAndWaitForPageAsync(() => Page.GetByText("Click Here").ClickAsync());
        await popup.WaitForLoadStateAsync();

        Assert.Contains("https://the-internet.herokuapp.com/windows/new", urls);
    }

    [TestMethod]
    public async Task DataUrl()
    {
        var urls = new List<string>();

        async Task Record(IRoute route)
        {
            urls.Add(route.Request.Url);
            await route.FallbackAsync();
        }

        await Context.RouteAsync("**/*", Record);

        await Page.GotoAsync("https://the-internet.herokuapp.com/windows");
        var text = await Page.EvaluateAsync<string>(CallDataUrl);

        Assert.AreEqual("hello", text);
        Assert.IsFalse(urls.Any(url => url.StartsWith("data:")));
    }
}
