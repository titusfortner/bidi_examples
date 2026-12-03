from playwright.sync_api import Page

CALL_HTTPBIN = "fetch('https://httpbin.org/get').then(response => response.json(), () => 'rejected')"


def test_mock_with_cors_headers(page: Page):
    page.goto("https://demo.playwright.dev/api-mocking/")
    page.route(
        "https://httpbin.org/get",
        lambda route: route.fulfill(json={"mocked": True}, headers={"Access-Control-Allow-Origin": "*"}),
    )

    result = page.evaluate(CALL_HTTPBIN)

    assert result == {"mocked": True}


def test_mock_without_cors_headers(page: Page):
    page.goto("https://demo.playwright.dev/api-mocking/")
    page.route("https://httpbin.org/get", lambda route: route.fulfill(json={"mocked": True}))

    result = page.evaluate(CALL_HTTPBIN)

    assert result == {"mocked": True}
