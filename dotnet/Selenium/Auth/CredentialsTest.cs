using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Auth;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class CredentialsTest : DriverTest
{
    [TestMethod]
    public async Task Credentials()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        await using var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCredentials(new AuthCredentials("admin", "admin")));
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });

        StringAssert.Contains(Driver.FindElement(By.TagName("body")).Text, "Congratulations! You must have the proper credentials.");
    }
}
