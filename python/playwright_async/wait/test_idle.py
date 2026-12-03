from playwright.async_api import Page


async def test_wait_for_idle(page: Page):
    await page.goto("https://demo.playwright.dev/api-mocking/", wait_until="networkidle")

    assert await page.get_by_text("Strawberry").is_visible()
