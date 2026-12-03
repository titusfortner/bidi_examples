using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.RequestBody;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class MatchTest : DriverTest
{
    private const string CallGetUser = "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify({operationName: 'GetUser'})}).then(response => response.text())";
    private const string CallGetOrders = "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify({operationName: 'GetOrders'})}).then(response => response.text())";

    [TestMethod]
    public async Task MockByOperation()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/post"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            var body = await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector });
            if ((string?)JsonNode.Parse((string)body)!["operationName"] == "GetUser")
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "application/json")],
                    Body = """{"data":{"user":"Mocked User"}}"""
                });
            else
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://httpbin.org/html", new() { Wait = ReadinessState.Complete });
        var first = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallGetUser, awaitPromise: true))!)!;
        var second = JsonNode.Parse((await context.Script.EvaluateAsync<string>(CallGetOrders, awaitPromise: true))!)!;

        Assert.AreEqual("""{"data":{"user":"Mocked User"}}""", first.ToJsonString());
        Assert.AreEqual("GetOrders", (string?)second["json"]!["operationName"]);
    }
}
