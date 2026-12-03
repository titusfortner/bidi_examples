namespace Playwright.ResponseBody;

[TestClass]
public class ReadTest : BrowserTest
{
    [TestMethod]
    public async Task ReadJson()
    {
        var response = await Page.RunAndWaitForResponseAsync(
            () => Page.GotoAsync("https://demo.playwright.dev/api-mocking/"),
            "https://demo.playwright.dev/api-mocking/api/v1/fruits");

        var fruits = await response.JsonAsync();

        Assert.IsTrue(fruits!.Value.EnumerateArray().Any(fruit => fruit.GetProperty("name").GetString() == "Strawberry"));
    }

    [TestMethod]
    public async Task SaveImage()
    {
        var response = await Page.GotoAsync("https://httpbin.org/image/png");
        var image = Path.Combine(Directory.CreateTempSubdirectory().FullName, "image.png");
        await File.WriteAllBytesAsync(image, await response!.BodyAsync());

        CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, (await File.ReadAllBytesAsync(image))[..4]);
    }
}
