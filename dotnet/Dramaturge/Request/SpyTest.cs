using System.Collections.Concurrent;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using WebDriverBiDi.Network;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class SpyTest : PageTest
{
    private const string CallHeaders = "() => fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.text())";

    [TestMethod]
    public async Task Called()
    {
        ConcurrentQueue<RequestData> requests = new();
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
        {
            requests.Enqueue(route.Request);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");

        Assert.IsNotEmpty(requests);
    }

    [TestMethod]
    public async Task CalledTimes()
    {
        ConcurrentQueue<RequestData> requests = new();
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
        {
            requests.Enqueue(route.Request);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
        for (int i = 0; i < 2; i++)
        {
            await Page.ReloadAsync();
            await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
        }

        Assert.HasCount(3, requests);
    }

    [TestMethod]
    public async Task NeverCalled()
    {
        ConcurrentQueue<RequestData> requests = new();
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
        {
            requests.Enqueue(route.Request);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");

        Assert.IsFalse(requests.Any(request => request.Method == "POST"));
    }

    [TestMethod]
    public async Task CalledWithHeader()
    {
        ConcurrentQueue<RequestData> requests = new();
        await Page.RouteAsync("https://httpbin.org/headers", route =>
        {
            requests.Enqueue(route.Request);
            return Task.CompletedTask;
        });

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<string>(CallHeaders);
        ReadOnlyHeader version = requests.First().Headers.Single(header => header.Name.Equals("x-app-version", StringComparison.OrdinalIgnoreCase));

        Assert.AreEqual("1.0", version.Value.Value);
    }
}
