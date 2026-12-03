using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Auth;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class ChangeTest : DriverTest
{
    [TestMethod]
    public async Task ChangeCredentials()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var admin = await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        var adminHandler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("admin", "admin")));
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });
        var theInternetBody = Driver.FindElement(By.TagName("body")).Text;

        await adminHandler.DisposeAsync();
        await bidi.Network.RemoveInterceptAsync(admin.Intercept);
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        await using var aliceHandler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("alice", "wonderland")));
        });

        await context.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland", new() { Wait = ReadinessState.Complete });
        var httpbinBody = Driver.FindElement(By.TagName("body")).Text;

        StringAssert.Contains(theInternetBody, "Congratulations!");
        StringAssert.Contains(httpbinBody, "\"user\": \"alice\"");
    }

    [TestMethod]
    [SkipBrowser("firefox", "Firefox opens its own credentials prompt for a challenge no handler answers, and navigation waits on it")]
    public async Task RemoveCredentials()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var intercept = await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            var credentials = new Uri(e.Request.Url).Host == "httpbin.org"
                ? new AuthCredentials("alice", "wonderland")
                : new AuthCredentials("admin", "admin");
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(credentials));
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });
        var theInternetBody = Driver.FindElement(By.TagName("body")).Text;

        await handler.DisposeAsync();
        await bidi.Network.RemoveInterceptAsync(intercept.Intercept);

        var navigation = await Assert.ThrowsAsync<BiDiException>(() => context.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland"));
        var httpbinBody = Driver.FindElement(By.TagName("body")).Text;

        StringAssert.Contains(theInternetBody, "Congratulations!");
        StringAssert.Contains(navigation.Message, "ERR_INVALID_AUTH_CREDENTIALS");
        Assert.DoesNotContain("\"user\": \"alice\"", httpbinBody);
    }
}
