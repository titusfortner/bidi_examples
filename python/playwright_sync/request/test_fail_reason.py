from playwright.sync_api import Page


def test_fail_with_reason(page: Page):
    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.abort("connectionrefused"))

    with page.expect_event(
        "requestfailed", lambda request: request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"
    ) as failed:
        page.goto("https://demo.playwright.dev/api-mocking/")

    assert "CONNECTION_REFUSED" in failed.value.failure
