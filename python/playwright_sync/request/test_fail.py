from playwright.sync_api import Page

CALL_FRUITS = "fetch('api/v1/fruits').then(() => 'resolved', () => 'rejected')"


def test_fail_request(page: Page):
    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.abort())

    page.goto("https://demo.playwright.dev/api-mocking/")
    result = page.evaluate(CALL_FRUITS)

    assert result == "rejected"


def test_fail_with_reason(page: Page):
    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.abort("connectionrefused"))

    with page.expect_event(
        "requestfailed", lambda request: request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"
    ) as failed:
        page.goto("https://demo.playwright.dev/api-mocking/")

    assert "CONNECTION_REFUSED" in failed.value.failure
