using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockJsonTest : PageTest
{
    private static readonly string FruitsFile = Path.Combine(AppContext.BaseDirectory, "fixtures", "fruits.json");

    [TestMethod]
    public async Task MockInline()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            200,
            """[{"name":"Mocked Fruit","id":1}]""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Mocked Fruit");
        await Expect(Page.Locate(new CssLocator("body"))).Not.ToContainTextAsync("Strawberry");
    }

    [TestMethod]
    public async Task MockFromFile()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            200,
            File.ReadAllText(FruitsFile),
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Fixture Apple");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Fixture Banana");
    }
}
