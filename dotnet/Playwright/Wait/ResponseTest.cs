namespace Playwright.Wait;

[TestClass]
public class ResponseTest : BrowserTest
{
    [TestMethod]
    public async Task WaitForResponse()
    {
        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.GotoAsync("https://demo.playwright.dev/api-mocking/"),
            "https://demo.playwright.dev/api-mocking/api/v1/fruits");

        Assert.AreEqual(200, response.Status);
    }
}
