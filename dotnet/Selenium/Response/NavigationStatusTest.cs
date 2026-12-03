using System.Collections.Concurrent;
using OpenQA.Selenium.BiDi;

namespace Selenium.Response;

[TestClass]
public class NavigationStatusTest : DriverTest
{
    [TestMethod]
    public async Task NavigationStatus()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var statuses = new ConcurrentDictionary<string, int>();
        await using var recorder = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
        {
            if (e.Navigation is not null) statuses[e.Request.Url] = e.Response.Status;
        });

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/status_codes/404");
        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/status_codes/200");

        Assert.AreEqual(404, statuses["https://the-internet.herokuapp.com/status_codes/404"]);
        Assert.AreEqual(200, statuses["https://the-internet.herokuapp.com/status_codes/200"]);
    }
}
