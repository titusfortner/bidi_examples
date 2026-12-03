using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockTimesTest : PageTest
{
    private const string CallGet = "() => fetch('/get').then(response => response.status)";

    [TestMethod]
    public async Task MockFirstCall()
    {
        int calls = 0;
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => calls++ == 0
            ? route.FulfillAsync(200, """[{"name":"Mocked Fruit","id":1}]""", new Dictionary<string, string> { ["Content-Type"] = "application/json" })
            : Task.CompletedTask);

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Mocked Fruit");
        await Page.ReloadAsync();

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
    }

    [TestMethod]
    public async Task FailThenSucceed()
    {
        int calls = 0;
        await Page.RouteAsync("https://httpbin.org/get", route => calls++ == 0 ? route.FulfillAsync(503) : Task.CompletedTask);

        await Page.NavigateAsync("https://httpbin.org/html");
        int first = await Page.EvaluateAsync<int>(CallGet);
        int second = await Page.EvaluateAsync<int>(CallGet);

        Assert.AreEqual(503, first);
        Assert.AreEqual(200, second);
    }
}
