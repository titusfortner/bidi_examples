from playwright.sync_api import Page


def test_wait_for_response(page: Page):
    with page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as response:
        page.goto("https://demo.playwright.dev/api-mocking/")

    assert response.value.status == 200
