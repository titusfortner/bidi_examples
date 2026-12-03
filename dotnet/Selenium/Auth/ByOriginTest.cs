using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Auth;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class ByOriginTest : DriverTest
{
    [TestMethod]
    public async Task CredentialsPerOrigin()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var theInternet = await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired], new()
        {
            UrlPatterns = [new PatternUrlPattern { Hostname = "the-internet.herokuapp.com" }]
        });
        await using var theInternetHandler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (e.Intercepts?.Contains(theInternet.Intercept) != true) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("admin", "admin")));
        });
        var httpbin = await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired], new()
        {
            UrlPatterns = [new PatternUrlPattern { Hostname = "httpbin.org" }]
        });
        await using var httpbinHandler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (e.Intercepts?.Contains(httpbin.Intercept) != true) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("alice", "wonderland")));
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });
        var theInternetBody = Driver.FindElement(By.TagName("body")).Text;
        await context.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland", new() { Wait = ReadinessState.Complete });
        var httpbinBody = Driver.FindElement(By.TagName("body")).Text;

        StringAssert.Contains(theInternetBody, "Congratulations!");
        StringAssert.Contains(httpbinBody, "\"user\": \"alice\"");
    }

    [TestMethod]
    [SkipBrowser("firefox", "Firefox opens its own credentials prompt for a challenge no handler answers, and navigation waits on it")]
    public async Task OriginWithoutCredentials()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired], new()
        {
            UrlPatterns = [new PatternUrlPattern { Hostname = "the-internet.herokuapp.com" }]
        });
        await using var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("admin", "admin")));
        });

        var navigation = await Assert.ThrowsAsync<BiDiException>(() => context.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland"));

        StringAssert.Contains(navigation.Message, "ERR_INVALID_AUTH_CREDENTIALS");
        Assert.DoesNotContain("\"user\": \"alice\"", Driver.FindElement(By.TagName("body")).Text);
    }

    [TestMethod]
    public async Task CredentialsByUrl()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        await using var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            ContinueWithAuth answer = new Uri(e.Request.Url).Host switch
            {
                "the-internet.herokuapp.com" => new ContinueWithAuthCredentials(new AuthCredentials("admin", "admin")),
                "httpbin.org" => new ContinueWithAuthCredentials(new AuthCredentials("alice", "wonderland")),
                _ => new ContinueWithAuthCancel()
            };
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, answer);
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });
        var theInternetBody = Driver.FindElement(By.TagName("body")).Text;
        await context.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland", new() { Wait = ReadinessState.Complete });
        var httpbinBody = Driver.FindElement(By.TagName("body")).Text;

        StringAssert.Contains(theInternetBody, "Congratulations!");
        StringAssert.Contains(httpbinBody, "\"user\": \"alice\"");
    }
}
