from playwright.async_api import Page, Request

CALL_INVALID = "fetch('https://nonexistent.invalid/').then(() => 'resolved', () => 'rejected')"


async def test_log_failed_requests(page: Page):
    failures = []

    async def record(request: Request):
        failures.append((request.url, request.failure))

    page.on("requestfailed", record)

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_INVALID)

    url, error = failures[0]
    assert url == "https://nonexistent.invalid/"
    assert error
