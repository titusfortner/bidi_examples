from playwright.async_api import Page

CALL_DRIP = "fetch('/drip?numbytes=5&duration=2').then(() => null)"


async def test_wait_until_finished(page: Page):
    await page.goto("https://httpbin.org/html")

    async with page.expect_request_finished(lambda request: "/drip" in request.url) as request:
        await page.evaluate(CALL_DRIP)

    response = await (await request.value).response()
    assert len(await response.body()) == 5
