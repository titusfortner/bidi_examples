using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class FailTest : BrowserTest
{
    private const string CallFruits = "fetch('api/v1/fruits').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task FailRequest()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.AbortAsync());

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");
        var result = await Page.EvaluateAsync<string>(CallFruits);

        Assert.AreEqual("rejected", result);
    }

    [TestMethod]
    public async Task FailWithReason()
    {
        await Page.RouteAsync("https://demo.playwright.dev/api-mocking/api/v1/fruits", route => route.AbortAsync("connectionrefused"));

        var failed = new TaskCompletionSource<IRequest>();
        Page.RequestFailed += (_, request) =>
        {
            if (request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits")
            {
                failed.TrySetResult(request);
            }
        };

        await Page.GotoAsync("https://demo.playwright.dev/api-mocking/");

        Assert.Contains("CONNECTION_REFUSED", (await failed.Task.WaitAsync(TimeSpan.FromSeconds(30))).Failure!);
    }
}
