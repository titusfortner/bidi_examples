from playwright.async_api import Page


async def test_wait_for_response(page: Page):
    async with page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as response:
        await page.goto("https://demo.playwright.dev/api-mocking/")

    assert (await response.value).status == 200
