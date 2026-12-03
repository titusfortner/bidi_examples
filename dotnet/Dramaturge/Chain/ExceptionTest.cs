using System.Collections.Concurrent;
using Dramaturge.MSTest;

namespace DramaturgeExamples.Chain;

[TestClass]
public class ExceptionTest : PageTest
{
    private const string CallHeaders = "() => fetch('/headers').then(response => String(response.status), () => 'rejected')";

    [TestMethod]
    public async Task HandlerRaises()
    {
        ConcurrentQueue<string> ran = new();
        ConcurrentQueue<string> log = new();
        Browser.Group.OnLogMessage.AddObserver(message => log.Enqueue(message.Message));

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.RouteAsync("https://httpbin.org/headers", route =>
        {
            ran.Enqueue(route.Request.Url);
            return route.ContinueAsync();
        });
        await Page.RouteAsync("https://httpbin.org/headers", route => throw new InvalidOperationException("handler failed"));
        string result = await Page.EvaluateAsync<string>(CallHeaders);

        Assert.AreEqual("200", result);
        Assert.IsEmpty(ran);
        Assert.IsTrue(log.Any(message => message.Contains("handler failed")));
    }
}
