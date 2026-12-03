import json

from playwright.sync_api import BrowserContext, Page


def test_background_tab_only(context: BrowserContext, page: Page):
    second = context.new_page()
    page.bring_to_front()
    second.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    page.goto("https://httpbin.org/headers")
    first_echo = json.loads(page.inner_text("body"))
    second.goto("https://httpbin.org/headers")
    second_echo = json.loads(second.inner_text("body"))

    assert "X-Test" not in first_echo["headers"]
    assert second_echo["headers"]["X-Test"] == "1"
