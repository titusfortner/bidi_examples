import json

from playwright.sync_api import Page


def test_rewrite_host(page: Page):
    page.route(
        "https://example.com/anything",
        lambda route: route.continue_(url="https://httpbin.org/anything"),
    )

    page.goto("https://example.com/anything")
    echo = json.loads(page.inner_text("body"))

    assert "headers" in echo


def test_add_query_parameter(page: Page):
    page.route("https://httpbin.org/anything", lambda route: route.continue_(url=route.request.url + "?debug=1"))

    page.goto("https://httpbin.org/anything")
    echo = json.loads(page.inner_text("body"))

    assert echo["args"] == {"debug": "1"}
