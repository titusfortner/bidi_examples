using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Registration;

[TestClass]
public class RemoveTest : PageTest
{
    [TestMethod]
    public async Task RemoveHandler()
    {
        RouteRegistration mock = await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            200,
            """[{"name":"Mocked Fruit","id":1}]""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Mocked Fruit");
        await mock.RemoveAsync();
        await Page.ReloadAsync();

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
    }

    [TestMethod]
    public async Task ClearHandlers()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            200,
            """[{"name":"Mocked Fruit","id":1}]""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));
        await Page.RouteAsync(request => new Uri(request.Url).AbsolutePath.EndsWith(".css"), route => route.AbortAsync());

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Mocked Fruit");
        await Page.UnrouteAllAsync();
        await Page.ReloadAsync();

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
    }

    [TestMethod]
    public async Task RemoveWhileInFlight()
    {
        TaskCompletionSource inFlight = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource removed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RouteRegistration mock = await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", async route =>
        {
            inFlight.SetResult();
            await removed.Task;
            await route.FulfillAsync(200, """[{"name":"Mocked Fruit","id":1}]""", new Dictionary<string, string> { ["Content-Type"] = "application/json" });
        });

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await inFlight.Task;
        await mock.RemoveAsync();
        removed.SetResult();
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Mocked Fruit");
        await Page.ReloadAsync();

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
    }
}
