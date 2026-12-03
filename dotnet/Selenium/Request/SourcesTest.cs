using System.Collections.Concurrent;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

[TestClass]
public class SourcesTest : DriverTest
{
    private const string CallDataUrl = "return fetch('data:text/plain,hello').then(response => response.text())";

    [TestMethod]
    public async Task Iframe()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var urls = new ConcurrentQueue<string>();
        await using var recorder = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => urls.Enqueue(e.Request.Url));

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/nested_frames");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(_ => urls.Contains("https://the-internet.herokuapp.com/frame_left"));

        CollectionAssert.Contains(urls.ToList(), "https://the-internet.herokuapp.com/frame_top");
        CollectionAssert.Contains(urls.ToList(), "https://the-internet.herokuapp.com/frame_left");
    }

    [TestMethod]
    public async Task Popup()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var urls = new ConcurrentQueue<string>();
        await using var recorder = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => urls.Enqueue(e.Request.Url));

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/windows");
        Driver.FindElement(By.LinkText("Click Here")).Click();
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(_ => urls.Contains("https://the-internet.herokuapp.com/windows/new"));

        CollectionAssert.Contains(urls.ToList(), "https://the-internet.herokuapp.com/windows/new");
    }

    [TestMethod]
    public async Task DataUrl()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var urls = new ConcurrentQueue<string>();
        await using var recorder = await bidi.Network.BeforeRequestSent.SubscribeAsync(e => urls.Enqueue(e.Request.Url));

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/windows");
        var text = Driver.ExecuteScript(CallDataUrl);
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(_ => urls.Contains("data:text/plain,hello"));

        Assert.AreEqual("hello", text);
        Assert.IsTrue(urls.Contains("data:text/plain,hello"));
    }
}
