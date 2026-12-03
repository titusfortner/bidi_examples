using OpenQA.Selenium;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Auth;

// Classic navigation hangs in Chrome while a request is intercepted (SeleniumHQ/selenium#17373).
[TestClass]
public class RejectedTest : DriverTest
{
    [TestMethod]
    public async Task WrongCredentials()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        var answered = false;
        // Browsers re-challenge rejected credentials (Firefox without end), so the handler cancels the second challenge.
        await using var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            ContinueWithAuth answer = answered
                ? new ContinueWithAuthCancel()
                : new ContinueWithAuthCredentials(new AuthCredentials("admin", "wrong"));
            answered = true;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, answer);
        });
        var statuses = new List<int>();
        await using var responses = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
        {
            if (e.Request.Url == "https://the-internet.herokuapp.com/basic_auth") statuses.Add(e.Response.Status);
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });

        Assert.DoesNotContain("Congratulations!", Driver.FindElement(By.TagName("body")).Text);
        Assert.AreEqual(401, statuses.Last());
    }

    [TestMethod]
    public async Task Cancel()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await bidi.Network.AddInterceptAsync([InterceptPhase.AuthRequired]);
        await using var handler = await bidi.Network.AuthRequired.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            await bidi.Network.ContinueWithAuthAsync(e.Request.Request, new ContinueWithAuthCancel());
        });

        await context.NavigateAsync("https://the-internet.herokuapp.com/basic_auth", new() { Wait = ReadinessState.Complete });

        Assert.AreEqual("Not authorized", Driver.FindElement(By.TagName("body")).Text);
    }
}
