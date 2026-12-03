from playwright.sync_api import Page, Route

CALL_GET = "fetch('/get').then(() => 'resolved', () => 'rejected')"


def test_fail_response(page: Page):
    def fail_after_response(route: Route):
        route.fetch()
        route.abort()

    page.goto("https://httpbin.org/html")
    page.route("https://httpbin.org/get", fail_after_response)

    result = page.evaluate(CALL_GET)

    assert result == "rejected"
