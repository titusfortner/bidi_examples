using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockOverrideTest : PageTest
{
    [TestInitialize]
    public async Task MockDefaultFruit()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            200,
            """[{"name":"Default Fruit","id":1}]""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));
    }

    [TestMethod]
    public async Task DefaultMock()
    {
        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Default Fruit");
    }

    [TestMethod]
    public async Task OverrideMock()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            200,
            """[{"name":"Override Fruit","id":1}]""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Override Fruit");
    }
}
