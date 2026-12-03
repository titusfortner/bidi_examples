using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.RequestBody;

[TestClass]
public class ReadTest : DriverTest
{
    private const string CallPost = "return fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify({name: 'cherry'})}).then(response => response.text())";
    private const string CallPostBytes = "return fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/octet-stream'}, body: new Uint8Array([0x00, 0xFF, 0x10, 0x80])}).then(response => response.text())";
    private static readonly string UploadFile = Path.Combine(AppContext.BaseDirectory, "fixtures", "upload.txt");

    [TestMethod]
    public async Task ReadJson()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        var kept = new TaskCompletionSource<BytesValue>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://httpbin.org/post") return;
            kept.TrySetResult(await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }));
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/html");
        Driver.ExecuteScript(CallPost);
        var body = await kept.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual("""{"name":"cherry"}""", JsonNode.Parse((string)body)!.ToJsonString());
    }

    [TestMethod]
    public async Task Urlencoded()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        var kept = new TaskCompletionSource<BytesValue>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://httpbin.org/post") return;
            kept.TrySetResult(await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }));
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/forms/post");
        Driver.FindElement(By.Name("custname")).SendKeys("Ada");
        Driver.FindElement(By.XPath("//button[text()='Submit order']")).Click();
        var body = await kept.Task.WaitAsync(TimeSpan.FromSeconds(10));

        StringAssert.Contains((string)body, "custname=Ada");
    }

    [TestMethod]
    [SkipBrowser("chrome", "Chrome leaves the file content out of the collected multipart body")]
    [SkipBrowser("edge", "Edge leaves the file content out of the collected multipart body")]
    public async Task Multipart()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        var kept = new TaskCompletionSource<BytesValue>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://the-internet.herokuapp.com/upload" || e.Request.Method != "POST") return;
            kept.TrySetResult(await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }));
        });

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/upload");
        Driver.FindElement(By.Id("file-upload")).SendKeys(UploadFile);
        Driver.FindElement(By.Id("file-submit")).Click();
        var body = await kept.Task.WaitAsync(TimeSpan.FromSeconds(10));

        StringAssert.Contains((string)body, "filename=\"upload.txt\"");
        StringAssert.Contains((string)body, "hello upload");
    }

    [TestMethod]
    [SkipBrowser("chrome", "Chrome returns a binary request body as a string value holding base64 text")]
    [SkipBrowser("edge", "Edge returns a binary request body as a string value holding base64 text")]
    public async Task BinaryUpload()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        var kept = new TaskCompletionSource<BytesValue>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://httpbin.org/post") return;
            kept.TrySetResult(await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }));
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/html");
        Driver.ExecuteScript(CallPostBytes);
        var body = await kept.Task.WaitAsync(TimeSpan.FromSeconds(10));

        CollectionAssert.AreEqual(new byte[] { 0x00, 0xFF, 0x10, 0x80 }, ((Base64BytesValue)body).Value.ToArray());
    }

    [TestMethod]
    public async Task WithoutOptIn()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var kept = new TaskCompletionSource<BytesValue?>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://httpbin.org/post") return;
            try
            {
                kept.TrySetResult(await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request));
            }
            catch (BiDiException)
            {
                kept.TrySetResult(null);
            }
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/html");
        Driver.ExecuteScript(CallPost);
        var body = await kept.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.IsNull(body);
    }

    [TestMethod]
    public async Task WithOptIn()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        var kept = new TaskCompletionSource<BytesValue?>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://httpbin.org/post") return;
            try
            {
                kept.TrySetResult(await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }));
            }
            catch (BiDiException)
            {
                kept.TrySetResult(null);
            }
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/html");
        Driver.ExecuteScript(CallPost);
        var body = await kept.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual("""{"name":"cherry"}""", JsonNode.Parse((string)body!)!.ToJsonString());
    }
}
