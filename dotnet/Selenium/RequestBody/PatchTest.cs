using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.RequestBody;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class PatchTest : DriverTest
{
    private const string CallPost = "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify({name: 'cherry', qty: 2})}).then(response => response.text())";

    [TestMethod]
    public async Task PatchField()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/post"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            var body = JsonNode.Parse((string)await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }))!;
            body["name"] = "cherry pie";
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Body = body.ToJsonString(),
                Headers = [.. e.Request.Headers.Where(header => !header.Name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))]
            });
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallPost, awaitPromise: true))!)!;

        Assert.AreEqual("""{"name":"cherry pie","qty":2}""", echo["json"]!.ToJsonString());
    }
}
