using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockDelayTest : PageTest
{
    [TestMethod]
    public async Task DelayedMock()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", async route =>
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            await route.FulfillAsync(200, """[{"name":"Mocked Fruit","id":1}]""", new Dictionary<string, string> { ["Content-Type"] = "application/json" });
        });

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Loading...");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Mocked Fruit");
    }
}
