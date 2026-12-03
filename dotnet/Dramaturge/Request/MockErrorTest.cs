using Dramaturge.MSTest;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockErrorTest : PageTest
{
    private const string CallFruits = "() => fetch('api/v1/fruits').then(response => response.status)";

    [TestMethod]
    public async Task MockServerError()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.FulfillAsync(
            500,
            """{"error":"mocked failure"}""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        int status = await Page.EvaluateAsync<int>(CallFruits);

        Assert.AreEqual(500, status);
    }
}
