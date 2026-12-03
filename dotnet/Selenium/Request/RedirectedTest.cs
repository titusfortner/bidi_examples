using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Request;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class RedirectedTest : DriverTest
{
    [TestMethod]
    public async Task HandlerSeesEachHop()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [new PatternUrlPattern { Hostname = "httpbin.org" }]
        });
        var urls = new ConcurrentQueue<string>();
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            urls.Enqueue(e.Request.Url);
            await bidi.Network.ContinueRequestAsync(e.Request.Request);
        });

        await context.NavigateAsync("https://httpbin.org/redirect/2", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.AreEqual("https://httpbin.org/get", (string?)echo["url"]);
        CollectionAssert.AreEqual(
            new[] { "https://httpbin.org/redirect/2", "https://httpbin.org/relative-redirect/1", "https://httpbin.org/get" },
            urls.Where(url => !url.EndsWith("/favicon.ico")).ToArray());
    }

    [TestMethod]
    public async Task ChangesCarryOver()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = ["https://httpbin.org/redirect/2"] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
            {
                Headers = [.. e.Request.Headers, new Header("X-Test", "1")]
            });
        });

        await context.NavigateAsync("https://httpbin.org/redirect/2", new() { Wait = ReadinessState.Complete });
        var echo = JsonNode.Parse(Driver.FindElement(By.TagName("body")).Text)!;

        Assert.IsNull(echo["headers"]!["X-Test"]);
    }

    [TestMethod]
    public async Task RedirectChain()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var chain = new ConcurrentQueue<(int Status, string Url)>();
        await using var recorder = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
        {
            if (e.Request.Destination == "document") chain.Enqueue((e.Response.Status, e.Response.Url));
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/redirect/2");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(_ => chain.Count >= 3);

        CollectionAssert.AreEqual(
            new[] { (302, "https://httpbin.org/redirect/2"), (302, "https://httpbin.org/relative-redirect/1"), (200, "https://httpbin.org/get") },
            chain.ToArray());
    }
}
