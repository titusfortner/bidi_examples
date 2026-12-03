from playwright.async_api import Page


async def test_cancel(page: Page):
    await page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert await page.inner_text("body") == "Not authorized"
