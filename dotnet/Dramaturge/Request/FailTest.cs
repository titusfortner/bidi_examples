using Dramaturge.MSTest;

namespace DramaturgeExamples.Request;

[TestClass]
public class FailTest : PageTest
{
    private const string CallFruits = "() => fetch('api/v1/fruits').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task FailRequest()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.AbortAsync());

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        string result = await Page.EvaluateAsync<string>(CallFruits);

        Assert.AreEqual("rejected", result);
    }
}
