import json

from playwright.sync_api import Page


def test_mock_redirect(page: Page):
    page.route(
        "https://example.com/",
        lambda route: route.fulfill(status=302, headers={"Location": "https://httpbin.org/get"}),
    )

    page.goto("https://example.com/")
    echo = json.loads(page.inner_text("body"))

    assert echo["url"] == "https://httpbin.org/get"
