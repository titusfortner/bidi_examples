import json

from playwright.sync_api import BrowserContext, Page


def test_tab_opened_later(context: BrowserContext, page: Page):
    context.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    new_tab = context.new_page()
    new_tab.goto("https://httpbin.org/headers")
    echo = json.loads(new_tab.inner_text("body"))

    assert echo["headers"]["X-Test"] == "1"
