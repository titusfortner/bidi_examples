using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Auth;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class NewTabTest : DriverTest
{
    [TestMethod]
    public async Task TabOpenedLater()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        await using var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("admin", "admin")));
        });

        var tab = (await bidi.BrowsingContext.CreateAsync(ContextType.Tab)).Context;
        await tab.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });
        Driver.SwitchTo().Window(tab.Id);

        StringAssert.Contains(Driver.FindElement(By.TagName("body")).Text, "Congratulations!");
    }

    [TestMethod]
    [SkipBrowser("firefox", "Firefox opens its own credentials prompt for a challenge no handler answers, and navigation waits on it")]
    public async Task OneTabOnly()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var first = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var second = (await bidi.BrowsingContext.CreateAsync(ContextType.Tab)).Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired], new() { Contexts = [first] });
        await using var handler = await first.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            var credentials = new Uri(e.Request.Url).Host == "httpbin.org"
                ? new AuthCredentials("alice", "wonderland")
                : new AuthCredentials("admin", "admin");
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(credentials));
        });

        await first.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });
        Driver.SwitchTo().Window(first.Id);
        var firstBody = Driver.FindElement(By.TagName("body")).Text;
        var navigation = await Assert.ThrowsAsync<BiDiException>(() => second.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland"));
        Driver.SwitchTo().Window(second.Id);
        var secondBody = Driver.FindElement(By.TagName("body")).Text;

        StringAssert.Contains(firstBody, "Congratulations!");
        StringAssert.Contains(navigation.Message, "ERR_INVALID_AUTH_CREDENTIALS");
        Assert.DoesNotContain("\"user\": \"alice\"", secondBody);
    }
}
