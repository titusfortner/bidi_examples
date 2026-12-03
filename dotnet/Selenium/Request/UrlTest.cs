using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class UrlTest : DriverTest
{
    [TestMethod]
    [SkipBrowser("firefox", "Firefox closes the BiDi connection when a request is continued to another host")]
    public async Task RewriteHost()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://example.com/anything"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new() { Url = "https://httpbin.org/anything" });
        });

        await context.NavigateAsync("https://example.com/anything", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.IsNotNull(echo["headers"]);
    }

    [TestMethod]
    public async Task AddQueryParameter()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/anything"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new() { Url = e.Request.Url + "?debug=1" });
        });

        await context.NavigateAsync("https://httpbin.org/anything", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("""{"debug":"1"}""", echo["args"]!.ToJsonString());
    }
}
