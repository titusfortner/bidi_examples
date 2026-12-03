using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Request;

// Classic navigation, clicks and waits hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class BodyTest : DriverTest
{
    [TestMethod]
    public async Task ReplaceBody()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/post"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            const string body = "custname=Replaced";
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Body = body,
                Headers = [.. e.Request.Headers.Where(header => !header.Name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))]
            });
        });

        await context.NavigateAsync("https://httpbin.org/forms/post", new() { Wait = ReadinessState.Complete });
        Driver.FindElement(By.Name("custname")).SendKeys("Original");
        await using var loads = await context.Load.StreamAsync();
        await context.Script.EvaluateAsync("document.querySelector('form button').click()", awaitPromise: false);
        await loads.ReadAllAsync().FirstAsync(load => load.Url == "https://httpbin.org/post");
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("""{"custname":"Replaced"}""", echo["form"]!.ToJsonString());
    }
}
