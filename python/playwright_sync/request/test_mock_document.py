from playwright.sync_api import Page


def test_mock_document(page: Page):
    page.route(
        "https://example.com/",
        lambda route: route.fulfill(body="<h1>Mocked Page</h1>", content_type="text/html"),
    )

    page.goto("https://example.com/")

    assert page.inner_text("h1") == "Mocked Page"
