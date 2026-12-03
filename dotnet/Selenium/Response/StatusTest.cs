using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Response;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class StatusTest : DriverTest
{
    private const string CallGet = "fetch('/get').then(response => response.status)";
    private const string CallNotFound = "fetch('/status/404').then(async response => JSON.stringify({status: response.status, json: await response.json()}))";

    [TestMethod]
    [SkipBrowser("firefox", "Firefox ignores the status code given to continueResponse")]
    public async Task ChangeStatus()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.ResponseStarted], new() { UrlPatterns = ["https://httpbin.org/get"] });
        await using var handler = await bidi.Network.ResponseStarted.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueResponseAsync(e.Request.Request, new() { StatusCode = 503, ReasonPhrase = "Service Unavailable" });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var status = await context.Script.EvaluateAsync<int>(CallGet, awaitPromise: true);

        Assert.AreEqual(503, status);
    }

    [TestMethod]
    [SkipBrowser("firefox", "Firefox supports a provided body only in the beforeRequestSent phase")]
    public async Task ChangeStatusAndBody()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.ResponseStarted], new() { UrlPatterns = ["https://httpbin.org/status/404"] });
        await using var handler = await bidi.Network.ResponseStarted.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
            {
                StatusCode = 200,
                ReasonPhrase = "OK",
                Headers = [new Header("Content-Type", "application/json")],
                Body = """{"found": true}"""
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var result = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallNotFound, awaitPromise: true))!)!;

        Assert.AreEqual("""{"status":200,"json":{"found":true}}""", result.ToJsonString());
    }
}
