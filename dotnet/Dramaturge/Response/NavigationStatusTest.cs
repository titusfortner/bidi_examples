using Dramaturge.MSTest;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Response;

[TestClass]
public class NavigationStatusTest : PageTest
{
    [TestMethod]
    public async Task NavigationStatus()
    {
        ResponseCompletedEventArgs notFound = await Page.RunAndWaitForResponseAsync(
            () => Page.NavigateAsync("https://the-internet.herokuapp.com/status_codes/404"),
            "https://the-internet.herokuapp.com/status_codes/404");
        ResponseCompletedEventArgs found = await Page.RunAndWaitForResponseAsync(
            () => Page.NavigateAsync("https://the-internet.herokuapp.com/status_codes/200"),
            "https://the-internet.herokuapp.com/status_codes/200");

        Assert.AreEqual(404UL, notFound.Response.Status);
        Assert.AreEqual(200UL, found.Response.Status);
    }
}
