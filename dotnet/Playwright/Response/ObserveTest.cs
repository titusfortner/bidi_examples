namespace Playwright.Response;

[TestClass]
public class ObserveTest : BrowserTest
{
    [TestMethod]
    public async Task StatusAndHeaders()
    {
        var responses = new List<(int Status, Dictionary<string, string> Headers)>();
        Page.Response += (_, response) =>
        {
            if (response.Url == "https://httpbin.org/response-headers?X-Demo=1")
            {
                responses.Add((response.Status, response.Headers));
            }
        };

        await Page.GotoAsync("https://httpbin.org/response-headers?X-Demo=1");

        var (status, headers) = responses[0];
        Assert.AreEqual(200, status);
        Assert.AreEqual("1", headers["x-demo"]);
    }

    [TestMethod]
    public async Task CollectErrors()
    {
        var errors = new List<(int, string)>();
        Page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                errors.Add((response.Status, response.Url));
            }
        };

        await Page.GotoAsync("https://the-internet.herokuapp.com/broken_images");

        Assert.Contains((404, "https://the-internet.herokuapp.com/asdf.jpg"), errors);
        Assert.Contains((404, "https://the-internet.herokuapp.com/hjkl.jpg"), errors);
    }
}
