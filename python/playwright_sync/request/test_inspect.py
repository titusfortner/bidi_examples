import json

from playwright.sync_api import Page, Route


def test_read_headers(page: Page):
    copied = {}

    def copy_headers(route: Route):
        copied.update(route.request.headers)
        route.continue_()

    page.route("https://httpbin.org/headers", copy_headers)

    page.goto("https://httpbin.org/headers")
    echo = json.loads(page.inner_text("body"))

    assert copied["user-agent"] == echo["headers"]["User-Agent"]
