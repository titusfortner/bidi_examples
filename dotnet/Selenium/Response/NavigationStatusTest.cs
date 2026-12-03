using OpenQA.Selenium.BiDi;

namespace Selenium.Response;

[TestClass]
public class NavigationStatusTest : DriverTest
{
    [TestMethod]
    public async Task NavigationStatus()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        await using var responses = await bidi.Network.ResponseCompleted.StreamAsync();

        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/status_codes/404");
        var notFound = await responses.ReadAllAsync()
            .FirstAsync(e => e.Navigation is not null && e.Request.Url == "https://the-internet.herokuapp.com/status_codes/404")
            .AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Driver.Navigate().GoToUrl("https://the-internet.herokuapp.com/status_codes/200");
        var found = await responses.ReadAllAsync()
            .FirstAsync(e => e.Navigation is not null && e.Request.Url == "https://the-internet.herokuapp.com/status_codes/200")
            .AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(404, notFound.Response.Status);
        Assert.AreEqual(200, found.Response.Status);
    }
}
