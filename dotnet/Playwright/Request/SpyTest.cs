using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class SpyTest : BrowserTest
{
    private const string CallHeaders = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())";

    [TestMethod]
    public async Task Called()
    {
        var requests = new List<IRequest>();
        Page.Request += (_, request) => requests.Add(request);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();

        Assert.IsTrue(requests.Any(request => request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"));
    }

    [TestMethod]
    public async Task CalledTimes()
    {
        var requests = new List<IRequest>();
        Page.Request += (_, request) => requests.Add(request);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
        for (var i = 0; i < 2; i++)
        {
            await Page.ReloadAsync();
            await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
        }

        var fruits = requests.Where(request => request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits");
        Assert.HasCount(3, fruits);
    }

    [TestMethod]
    public async Task NeverCalled()
    {
        var requests = new List<IRequest>();
        Page.Request += (_, request) => requests.Add(request);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();

        Assert.IsFalse(requests.Any(request =>
            request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits" && request.Method == "POST"));
    }

    [TestMethod]
    public async Task CalledWithHeader()
    {
        var requests = new List<IRequest>();
        Page.Request += (_, request) =>
        {
            if (request.Url == "https://httpbin.org/headers")
            {
                requests.Add(request);
            }
        };

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.EvaluateAsync(CallHeaders);

        Assert.AreEqual("1.0", requests[0].Headers["x-app-version"]);
    }
}
