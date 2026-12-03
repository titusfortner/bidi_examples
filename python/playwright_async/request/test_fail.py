from playwright.async_api import Page

CALL_FRUITS = "fetch('api/v1/fruits').then(() => 'resolved', () => 'rejected')"


async def test_fail_request(page: Page):
    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.abort())

    await page.goto("https://demo.playwright.dev/api-mocking/")
    result = await page.evaluate(CALL_FRUITS)

    assert result == "rejected"


async def test_fail_with_reason(page: Page):
    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.abort("connectionrefused"))

    async with page.expect_event(
        "requestfailed", lambda request: request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"
    ) as failed:
        await page.goto("https://demo.playwright.dev/api-mocking/")

    assert "CONNECTION_REFUSED" in (await failed.value).failure
