using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class MockTimesTest : BrowserTest
{
    private const string CallGet = "fetch('/get').then(response => response.status)";

    [TestMethod]
    public async Task MockFirstCall()
    {
        await Page.RouteAsync(
            "https://demo.playwright.dev/api-mocking/api/v1/fruits",
            route => route.FulfillAsync(new() { Json = new[] { new { name = "Mocked Fruit", id = 1 } } }),
            new() { Times = 1 });

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Mocked Fruit")).ToBeVisibleAsync();

        await Page.ReloadAsync();
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task FailThenSucceed()
    {
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(new() { Status = 503 }), new() { Times = 1 });

        await Page.GotoAsync("https://httpbin.org/html");
        var first = await Page.EvaluateAsync<int>(CallGet);
        var second = await Page.EvaluateAsync<int>(CallGet);

        Assert.AreEqual(503, first);
        Assert.AreEqual(200, second);
    }
}
