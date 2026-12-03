using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Playwright.Registration;

[TestClass]
public class RemoveTest : BrowserTest
{
    [TestMethod]
    public async Task RemoveHandler()
    {
        var mock = await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
            route.FulfillAsync(new() { Json = new[] { new { name = "Mocked Fruit", id = 1 } } }));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Mocked Fruit")).ToBeVisibleAsync();

        await mock.DisposeAsync();
        await Page.ReloadAsync();
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ClearHandlers()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
            route.FulfillAsync(new() { Json = new[] { new { name = "Mocked Fruit", id = 1 } } }));
        await Page.RouteAsync("**/*.css", route => route.AbortAsync());

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.GetByText("Mocked Fruit")).ToBeVisibleAsync();

        await Page.UnrouteAllAsync();
        await Page.ReloadAsync();
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task RemoveWhileInFlight()
    {
        var inFlight = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var removed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failed = new TaskCompletionSource<PlaywrightException>(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task HeldMock(IRoute route)
        {
            inFlight.SetResult();
            await removed.Task;
            try
            {
                await route.FulfillAsync(new() { Json = new[] { new { name = "Mocked Fruit", id = 1 } } });
            }
            catch (PlaywrightException error)
            {
                failed.SetResult(error);
            }
        }

        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", HeldMock);

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        await inFlight.Task;
        await Page.UnrouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", HeldMock);
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();

        removed.SetResult();
        Assert.Contains("Route is already handled", (await failed.Task).Message);

        await Page.ReloadAsync();
        await Expect(Page.GetByText("Strawberry")).ToBeVisibleAsync();
    }
}
