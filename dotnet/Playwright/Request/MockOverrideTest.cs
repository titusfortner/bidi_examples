using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class MockOverrideTest : BrowserTest
{
    [TestInitialize]
    public async Task DefaultFruit()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
            route.FulfillAsync(new() { Json = new[] { new { name = "Default Fruit", id = 1 } } }));
    }

    [TestMethod]
    public async Task DefaultMock()
    {
        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Default Fruit")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task OverrideMock()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
            route.FulfillAsync(new() { Json = new[] { new { name = "Override Fruit", id = 1 } } }));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Override Fruit")).ToBeVisibleAsync();
    }
}
