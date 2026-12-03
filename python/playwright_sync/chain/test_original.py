import json

from playwright.sync_api import Page, Route


def test_original_request(page: Page):
    seen = {}

    def record(route: Route):
        seen["current"] = route.request.headers.get("x-test")
        route.fallback()

    page.route("https://httpbin.org/headers", record)
    page.route(
        "https://httpbin.org/headers",
        lambda route: route.fallback(headers={**route.request.headers, "x-test": "1"}),
    )

    page.goto("https://httpbin.org/headers")
    echo = json.loads(page.inner_text("body"))

    assert seen["current"] == "1"
    assert echo["headers"]["X-Test"] == "1"
