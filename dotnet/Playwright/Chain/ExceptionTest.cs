using Microsoft.Playwright;

namespace Playwright.Chain;

[TestClass]
public class ExceptionTest : BrowserTest
{
    private const string CallHeaders =
        "Promise.race([fetch('/headers').then(() => 'resolved', () => 'rejected'), " +
        "new Promise(resolve => setTimeout(() => resolve('pending'), 2000))])";

    [TestMethod]
    public async Task HandlerRaises()
    {
        var ran = new List<string>();

        async Task Record(IRoute route)
        {
            ran.Add(route.Request.Url);
            await route.ContinueAsync();
        }

        Task Fail(IRoute route) => throw new InvalidOperationException("handler failed");

        await Page.GotoAsync("https://httpbin.org/html");
        await Page.RouteAsync("https://httpbin.org/headers", Record);
        await Page.RouteAsync("https://httpbin.org/headers", Fail);

        var result = await Page.EvaluateAsync<string>(CallHeaders);

        Assert.AreEqual("pending", result);
        Assert.IsEmpty(ran);
        // Playwright .NET does not rethrow the handler's exception; it is left as an unobserved task exception.
        Assert.AreEqual("", await Page.TitleAsync());
    }
}
