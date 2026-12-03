using System.Text;
using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.ResponseBody;

[TestClass]
public class ReadTest : DriverTest
{
    [TestMethod]
    public async Task ReadJson()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Response], 10_000_000);
        var captured = new TaskCompletionSource<BytesValue>();
        await using var handler = await bidi.Network.ResponseCompleted.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://demo.playwright.dev/api-mocking/api/v1/fruits") return;
            captured.TrySetResult(await bidi.Network.GetDataAsync(DataType.Response, e.Request.Request, new() { Collector = collector.Collector }));
        });

        Driver.Navigate().GoToUrl("https://demo.playwright.dev/api-mocking/");
        var body = await captured.Task.WaitAsync(TimeSpan.FromSeconds(10)) switch
        {
            StringBytesValue text => text.Value,
            Base64BytesValue bytes => Encoding.UTF8.GetString(bytes.Value.Span),
            _ => null
        };
        var fruits = JsonNode.Parse(body!)!.AsArray();

        Assert.IsTrue(fruits.Any(fruit => (string?)fruit!["name"] == "Strawberry"));
    }

    [TestMethod]
    public async Task SaveImage()
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Response], 10_000_000);
        var captured = new TaskCompletionSource<BytesValue>();
        await using var handler = await bidi.Network.ResponseCompleted.SubscribeAsync(async e =>
        {
            if (e.Request.Url != "https://httpbin.org/image/png") return;
            captured.TrySetResult(await bidi.Network.GetDataAsync(DataType.Response, e.Request.Request, new() { Collector = collector.Collector }));
        });

        Driver.Navigate().GoToUrl("https://httpbin.org/image/png");
        var image = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.png");
        await File.WriteAllBytesAsync(image, ((Base64BytesValue)await captured.Task.WaitAsync(TimeSpan.FromSeconds(10))).Value);

        CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(image)[..4]);
    }
}
