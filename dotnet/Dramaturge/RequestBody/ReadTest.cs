using System.Text.Json.Nodes;
using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.RequestBody;

[TestClass]
public class ReadTest : PageTest
{
    private const string CallPost = "() => fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify({name: 'cherry'})}).then(response => response.text())";
    private const string CallPostBytes = "() => fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/octet-stream'}, body: new Uint8Array([0x00, 0xFF, 0x10, 0x80])}).then(response => response.text())";
    private static readonly string UploadFile = Path.Combine(AppContext.BaseDirectory, "fixtures", "upload.txt");

    [TestMethod]
    public async Task ReadJson()
    {
        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<string>(CallPost);
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest post = traffic.Single(request => request.Url == "https://httpbin.org/post");

        Assert.AreEqual("""{"name":"cherry"}""", JsonNode.Parse(post.RequestBody)!.ToJsonString());
    }

    [TestMethod]
    public async Task Urlencoded()
    {
        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/forms/post");
        await Page.Locate(new CssLocator("input[name=custname]")).FillAsync("Ada");
        await Page.GetByRole("button", "Submit order").ClickAsync();
        await Page.WaitForUrlAsync("https://httpbin.org/post");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest post = traffic.Single(request => request.Url == "https://httpbin.org/post");

        Assert.Contains("custname=Ada", post.RequestBody);
    }

    [TestMethod]
    public async Task Multipart()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") is null or "chrome")
        {
            Assert.Inconclusive("Chrome gives the monitor an empty body for the multipart upload");
        }

        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/upload");
        await Page.Locate(new CssLocator("#file-upload")).SetInputFilesAsync([UploadFile]);
        await Page.Locate(new CssLocator("#file-submit")).ClickAsync();
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("File Uploaded!");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest upload = traffic.Single(request => request.Url == "https://the-internet.herokuapp.com/upload" && request.Method == "POST");

        Assert.Contains("filename=\"upload.txt\"", upload.RequestBody);
        Assert.Contains("hello upload", upload.RequestBody);
    }

    [TestMethod]
    public async Task BinaryUpload()
    {
        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<string>(CallPostBytes);
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest post = traffic.Single(request => request.Url == "https://httpbin.org/post");

        CollectionAssert.AreEqual(new byte[] { 0x00, 0xFF, 0x10, 0x80 }, Convert.FromBase64String(post.RequestBody));
    }

    [TestMethod]
    public async Task WithoutOptIn()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<string>(CallPost);
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest post = traffic.Single(request => request.Url == "https://httpbin.org/post");

        Assert.AreEqual(string.Empty, post.RequestBody);
    }

    [TestMethod]
    public async Task WithOptIn()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = true };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<string>(CallPost);
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest post = traffic.Single(request => request.Url == "https://httpbin.org/post");

        Assert.AreEqual("""{"name":"cherry"}""", JsonNode.Parse(post.RequestBody)!.ToJsonString());
    }
}
