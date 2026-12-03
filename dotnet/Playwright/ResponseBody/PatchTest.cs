using System.Text.Json.Nodes;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.ResponseBody;

[TestClass]
public class PatchTest : BrowserTest
{
    [TestMethod]
    public async Task PatchField()
    {
        static async Task AddLoquat(IRoute route)
        {
            var response = await route.FetchAsync();
            var fruits = JsonNode.Parse(await response.TextAsync())!.AsArray();
            fruits.Add(new JsonObject { ["name"] = "Loquat", ["id"] = 100 });
            await route.FulfillAsync(new() { Response = response, Json = fruits });
        }

        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", AddLoquat);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Loquat")).ToBeVisibleAsync();
    }
}
