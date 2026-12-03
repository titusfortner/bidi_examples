using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Observe;

[TestClass]
public class FetchErrorTest : DriverTest
{
    private const string CallInvalid = "return fetch('https://nonexistent.invalid/').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task LogFailedRequests()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var failure = new TaskCompletionSource<FetchErrorEventArgs>();
        await using var recorder = await bidi.Network.FetchError.SubscribeAsync(e => failure.TrySetResult(e));

        Driver.Navigate().GoToUrl("https://httpbin.org/html");
        Driver.ExecuteScript(CallInvalid);
        var error = await failure.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual("https://nonexistent.invalid/", error.Request.Url);
        Assert.IsFalse(string.IsNullOrEmpty(error.ErrorText));
    }
}
