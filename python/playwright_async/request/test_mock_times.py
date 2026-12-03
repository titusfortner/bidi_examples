from playwright.async_api import Page, expect

CALL_GET = "fetch('/get').then(response => response.status)"


async def test_mock_first_call(page: Page):
    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}]),
        times=1,
    )

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    await page.reload()
    await expect(page.get_by_text("Strawberry")).to_be_visible()


async def test_fail_then_succeed(page: Page):
    await page.route("https://httpbin.org/get", lambda route: route.fulfill(status=503), times=1)

    await page.goto("https://httpbin.org/html")
    first = await page.evaluate(CALL_GET)
    second = await page.evaluate(CALL_GET)

    assert first == 503
    assert second == 200
