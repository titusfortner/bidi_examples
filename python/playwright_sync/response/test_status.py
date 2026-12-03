from playwright.sync_api import Page, Route

CALL_GET = "fetch('/get').then(response => response.status)"
CALL_NOT_FOUND = "fetch('/status/404').then(async response => ({status: response.status, json: await response.json()}))"


def test_change_status(page: Page):
    def unavailable(route: Route):
        route.fulfill(response=route.fetch(), status=503)

    page.route("https://httpbin.org/get", unavailable)

    page.goto("https://httpbin.org/html")
    status = page.evaluate(CALL_GET)

    assert status == 503


def test_change_status_and_body(page: Page):
    def found(route: Route):
        route.fulfill(response=route.fetch(), status=200, json={"found": True})

    page.route("https://httpbin.org/status/404", found)

    page.goto("https://httpbin.org/html")
    result = page.evaluate(CALL_NOT_FOUND)

    assert result == {"status": 200, "json": {"found": True}}
