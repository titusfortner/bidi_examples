using System.Collections.Concurrent;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.Network;
using OpenQA.Selenium.Support.UI;

namespace Selenium.Response;

[TestClass]
public class ObserveTest : DriverTest
{
    [TestMethod]
    public async Task StatusAndHeaders()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var recorded = new TaskCompletionSource<ResponseData>();
        await using var recorder = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
        {
            if (e.Request.Url == "https://httpbin.org/response-headers?X-Demo=1") recorded.TrySetResult(e.Response);
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/response-headers?X-Demo=1");
        var response = await recorded.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(200, response.Status);
        Assert.AreEqual("1", (string)response.Headers.First(header => header.Name.Equals("x-demo", StringComparison.OrdinalIgnoreCase)).Value);
    }

    [TestMethod]
    public async Task CollectErrors()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var errors = new ConcurrentQueue<(int Status, string Url)>();
        await using var recorder = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
        {
            if (e.Response.Status >= 400) errors.Enqueue((e.Response.Status, e.Request.Url));
        });

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/broken_images");
        new WebDriverWait(Driver, TimeSpan.FromSeconds(10)).Until(_ => errors.Count >= 2);

        CollectionAssert.Contains(errors.ToList(), (404, "https://the-internet.herokuapp.com/asdf.jpg"));
        CollectionAssert.Contains(errors.ToList(), (404, "https://the-internet.herokuapp.com/hjkl.jpg"));
    }
}
