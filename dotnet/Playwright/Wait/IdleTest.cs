using Microsoft.Playwright;

namespace Playwright.Wait;

[TestClass]
public class IdleTest : BrowserTest
{
    [TestMethod]
    public async Task WaitForIdle()
    {
        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/", new() { WaitUntil = WaitUntilState.NetworkIdle });

        Assert.IsTrue(await Page.GetByText("Strawberry").IsVisibleAsync());
    }
}
