from playwright.async_api import Page, expect


async def test_log_requests(page: Page):
    log = []
    page.on("request", lambda request: log.append((request.method, request.url)))

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Strawberry")).to_be_visible()

    urls = [url for _, url in log]
    assert "https://demo.playwright.dev/api-mocking/" in urls
    assert "https://demo.playwright.dev/api-mocking/api/v1/fruits" in urls
