using System.Collections.Concurrent;
using Dramaturge;
using Dramaturge.MSTest;

namespace DramaturgeExamples.Request;

[TestClass]
public class SourcesTest : PageTest
{
    private const string CallDataUrl = "() => fetch('data:text/plain,hello').then(response => response.text())";

    [TestMethod]
    public async Task Iframe()
    {
        ConcurrentQueue<string> urls = new();
        await Browser.RouteAsync(request => true, route =>
        {
            urls.Enqueue(route.Request.Url);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://the-internet.herokuapp.com/nested_frames");

        Assert.Contains("https://the-internet.herokuapp.com/frame_top", urls);
        Assert.Contains("https://the-internet.herokuapp.com/frame_left", urls);
    }

    [TestMethod]
    public async Task Popup()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") is null or "chrome")
        {
            Assert.Inconclusive("With a browser route in place, Chrome opens no popup from the click");
        }

        ConcurrentQueue<string> urls = new();
        await Browser.RouteAsync(request => true, route =>
        {
            urls.Enqueue(route.Request.Url);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://the-internet.herokuapp.com/windows");
        Page popup = await Page.RunAndWaitForPopupAsync(() => Page.GetByRole("link", "Click Here").ClickAsync());
        await popup.WaitForLoadStateAsync();

        Assert.Contains("https://the-internet.herokuapp.com/windows/new", urls);
    }

    [TestMethod]
    public async Task DataUrl()
    {
        ConcurrentQueue<string> urls = new();
        await Browser.RouteAsync(request => true, route =>
        {
            urls.Enqueue(route.Request.Url);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://the-internet.herokuapp.com/windows");
        string text = await Page.EvaluateAsync<string>(CallDataUrl);

        Assert.AreEqual("hello", text);
        Assert.IsFalse(urls.Any(url => url.StartsWith("data:")));
    }
}
