from playwright.sync_api import Page, Request

CALL_INVALID = "fetch('https://nonexistent.invalid/').then(() => 'resolved', () => 'rejected')"


def test_log_failed_requests(page: Page):
    failures = []

    def record(request: Request):
        failures.append((request.url, request.failure))

    page.on("requestfailed", record)

    page.goto("https://httpbin.org/html")
    page.evaluate(CALL_INVALID)

    url, error = failures[0]
    assert url == "https://nonexistent.invalid/"
    assert error
