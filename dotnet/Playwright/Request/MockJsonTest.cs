using static Microsoft.Playwright.Assertions;

namespace Playwright.Request;

[TestClass]
public class MockJsonTest : BrowserTest
{
    private static readonly string FruitsFile = Path.Combine(AppContext.BaseDirectory, "cases", "fixtures", "fruits.json");

    [TestMethod]
    public async Task MockInline()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(new()
        {
            Status = 200,
            Headers = new Dictionary<string, string> { ["Content-Type"] = "application/json" },
            Body = """[{"name":"Mocked Fruit","id":1}]""",
        }));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Mocked Fruit")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Strawberry")).Not.ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task MockFromFile()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
            route.FulfillAsync(new() { Path = FruitsFile }));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.GetByText("Fixture Apple")).ToBeVisibleAsync();
        await Expect(Page.GetByText("Fixture Banana")).ToBeVisibleAsync();
    }
}
