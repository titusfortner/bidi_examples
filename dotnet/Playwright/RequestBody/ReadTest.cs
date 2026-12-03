using System.Text.Json;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.RequestBody;

[TestClass]
public class ReadTest : BrowserTest
{
    private const string CallPost =
        "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, " +
        "body: JSON.stringify({name: 'cherry'})}).then(response => response.json())";
    private static readonly string UploadFile = Path.Combine(AppContext.BaseDirectory, "cases", "fixtures", "upload.txt");
    private const string CallPostBytes =
        "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/octet-stream'}, " +
        "body: new Uint8Array([0x00, 0xFF, 0x10, 0x80])}).then(response => response.json())";

    [TestMethod]
    public async Task ReadJson()
    {
        var bodies = new List<string?>();

        async Task KeepBody(IRoute route)
        {
            bodies.Add(route.Request.PostData);
            await route.ContinueAsync();
        }

        await Page.RouteAsync("https://httpbin.org/post", KeepBody);

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.EvaluateAsync(CallPost);

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"name": "cherry"}"""), JsonElement.Parse(bodies[0]!)));
    }

    [TestMethod]
    public async Task Urlencoded()
    {
        var bodies = new List<string?>();

        async Task KeepBody(IRoute route)
        {
            bodies.Add(route.Request.PostData);
            await route.ContinueAsync();
        }

        await Page.RouteAsync("https://httpbin.org/post", KeepBody);

        await Page.GotoAsync("https://httpbin.org/forms/post");
        await Page.FillAsync("input[name=custname]", "Ada");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Submit order" }).ClickAsync();
        await Page.WaitForURLAsync("https://httpbin.org/post");

        Assert.Contains("custname=Ada", bodies[0]!);
    }

    [TestMethod]
    public async Task Multipart()
    {
        if ((Environment.GetEnvironmentVariable("BROWSER") ?? "chromium") == "chromium")
        {
            Assert.Inconclusive("Chromium leaves the file content out of the multipart body a route sees");
        }

        var bodies = new List<string?>();

        async Task KeepBody(IRoute route)
        {
            if (route.Request.Method == "POST")
            {
                bodies.Add(route.Request.PostData);
            }
            await route.ContinueAsync();
        }

        await Page.RouteAsync("https://the-internet.herokuapp.com/upload", KeepBody);

        await Page.GotoAsync("https://the-internet.herokuapp.com/upload");
        await Page.SetInputFilesAsync("#file-upload", UploadFile);
        await Page.ClickAsync("#file-submit");
        await Expect(Page.GetByText("File Uploaded!")).ToBeVisibleAsync();

        Assert.Contains("filename=\"upload.txt\"", bodies[0]!);
        Assert.Contains("hello upload", bodies[0]!);
    }

    [TestMethod]
    public async Task BinaryUpload()
    {
        var bodies = new List<byte[]?>();

        async Task KeepBody(IRoute route)
        {
            bodies.Add(route.Request.PostDataBuffer);
            await route.ContinueAsync();
        }

        await Page.RouteAsync("https://httpbin.org/post", KeepBody);

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.EvaluateAsync(CallPostBytes);

        CollectionAssert.AreEqual(new byte[] { 0x00, 0xFF, 0x10, 0x80 }, bodies[0]);
    }

    [TestMethod]
    public async Task WithoutOptIn()
    {
        var bodies = new List<string?>();

        async Task ReadBody(IRoute route)
        {
            bodies.Add(route.Request.PostData);
            await route.ContinueAsync();
        }

        await Page.RouteAsync("https://httpbin.org/post", ReadBody);

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.EvaluateAsync(CallPost);

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"name": "cherry"}"""), JsonElement.Parse(bodies[0]!)));
    }
}
