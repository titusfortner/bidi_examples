using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class FailTest : DriverTest
{
    private const string CallFruits = "fetch('api/v1/fruits').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task FailRequest()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = ["https://demo.playwright.dev/api-mocking/api/v1/fruits"]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.FailRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://demo.playwright.dev/api-mocking/", new() { Wait = ReadinessState.Complete });
        var result = await context.Script.EvaluateAsync<string>(CallFruits, awaitPromise: true);

        Assert.AreEqual("rejected", result);
    }
}
