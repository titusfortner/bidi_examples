namespace Playwright.Request;

[TestClass]
public class MockErrorTest : BrowserTest
{
    private const string CallFruits = "fetch('api/v1/fruits').then(response => response.status)";

    [TestMethod]
    public async Task MockServerError()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route =>
            route.FulfillAsync(new() { Status = 500, Json = new { error = "mocked failure" } }));

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        var status = await Page.EvaluateAsync<int>(CallFruits);

        Assert.AreEqual(500, status);
    }
}
