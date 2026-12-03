import json

from playwright.sync_api import Page, Response, Route


def test_handler_sees_each_hop(page: Page):
    urls = []

    def record(route: Route):
        urls.append(route.request.url)
        route.fallback()

    page.route("https://httpbin.org/**", record)

    page.goto("https://httpbin.org/redirect/2")
    echo = json.loads(page.inner_text("body"))

    assert echo["url"] == "https://httpbin.org/get"
    assert urls == ["https://httpbin.org/redirect/2"]


def test_changes_carry_over(page: Page):
    page.route(
        "https://httpbin.org/redirect/2",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    page.goto("https://httpbin.org/redirect/2")
    echo = json.loads(page.inner_text("body"))

    assert echo["headers"]["X-Test"] == "1"


def test_redirect_chain(page: Page):
    chain = []

    def record(response: Response):
        if response.request.resource_type == "document":
            chain.append((response.status, response.url))

    page.on("response", record)

    page.goto("https://httpbin.org/redirect/2")

    assert chain == [
        (302, "https://httpbin.org/redirect/2"),
        (302, "https://httpbin.org/relative-redirect/1"),
        (200, "https://httpbin.org/get"),
    ]
