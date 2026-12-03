from playwright.sync_api import Page

CALL_FRUITS = "fetch('api/v1/fruits').then(response => response.status)"


def test_mock_server_error(page: Page):
    page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(status=500, json={"error": "mocked failure"}),
    )

    page.goto("https://demo.playwright.dev/api-mocking/")
    status = page.evaluate(CALL_FRUITS)

    assert status == 500
