using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.Response;

[TestClass]
public class ReplaceBodyTest : BrowserTest
{
    [TestMethod]
    public async Task ReplaceBody()
    {
        static async Task Replace(IRoute route) =>
            await route.FulfillAsync(new() { Response = await route.FetchAsync(), Json = new[] { new { name = "Replaced Fruit", id = 1 } } });

        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", Replace);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Replaced Fruit")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Strawberry")).Not.ToBeVisibleAsync();
    }
}
