import json

from playwright.sync_api import Page


def test_change_method(page: Page):
    page.route("https://httpbin.org/anything", lambda route: route.continue_(method="POST"))

    page.goto("https://httpbin.org/anything")
    echo = json.loads(page.inner_text("body"))

    assert echo["method"] == "POST"
