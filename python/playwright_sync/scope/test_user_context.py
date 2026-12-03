import json

from playwright.sync_api import Browser, Page


def test_user_context_only(browser: Browser, page: Page):
    user_context = browser.new_context()
    user_context.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    new_tab = user_context.new_page()
    new_tab.goto("https://httpbin.org/headers")
    new_echo = json.loads(new_tab.inner_text("body"))
    page.goto("https://httpbin.org/headers")
    original_echo = json.loads(page.inner_text("body"))

    assert new_echo["headers"]["X-Test"] == "1"
    assert "X-Test" not in original_echo["headers"]
