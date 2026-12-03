using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Response;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class HeadersTest : DriverTest
{
    private const string CallCache = "fetch('/cache/60').then(response => response.headers.get('cache-control'))";

    [TestMethod]
    public async Task DisableCaching()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.ResponseStarted], new() { UrlPatterns = ["https://httpbin.org/cache/60"] });
        await using var handler = await bidi.Network.ResponseStarted.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            // Chrome rejects changed headers without a reason phrase, and HTTP/2 responses carry none.
            await bidi.Network.ContinueResponseAsync(e.Request.Request, new()
            {
                StatusCode = e.Response.Status,
                ReasonPhrase = "OK",
                Headers = [.. e.Response.Headers.Where(header => !header.Name.Equals("Cache-Control", StringComparison.OrdinalIgnoreCase)),
                    new Header("Cache-Control", "no-store")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var cacheControl = await context.Script.EvaluateAsync<string>(CallCache, awaitPromise: true);

        Assert.AreEqual("no-store", cacheControl);
    }
}
