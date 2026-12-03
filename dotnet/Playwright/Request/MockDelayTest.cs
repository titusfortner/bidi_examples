using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class MockDelayTest : BrowserTest
{
    [TestMethod]
    public async Task DelayedMock()
    {
        async Task Delayed(IRoute route)
        {
            await Page.WaitForTimeoutAsync(1000);
            await route.FulfillAsync(new() { Json = new[] { new { name = "Mocked Fruit", id = 1 } } });
        }

        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", Delayed);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Loading...")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Mocked Fruit")).ToBeVisibleAsync();
    }
}
