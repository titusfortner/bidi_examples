using Dramaturge.MSTest;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Wait;

[TestClass]
public class RequestTest : PageTest
{
    [TestMethod]
    public async Task WaitForRequest()
    {
        await Page.NavigateAsync("https://httpbin.org/forms/post");
        BeforeRequestSentEventArgs request = await Page.RunAndWaitForRequestAsync(
            () => Page.GetByRole("button", "Submit order").ClickAsync(),
            "https://httpbin.org/post");

        Assert.AreEqual("POST", request.Request.Method);
    }
}
