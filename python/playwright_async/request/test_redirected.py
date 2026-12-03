import json

from playwright.async_api import Page, Response, Route


async def test_handler_sees_each_hop(page: Page):
    urls = []

    async def record(route: Route):
        urls.append(route.request.url)
        await route.fallback()

    await page.route("https://httpbin.org/**", record)

    await page.goto("https://httpbin.org/redirect/2")
    echo = json.loads(await page.inner_text("body"))

    assert echo["url"] == "https://httpbin.org/get"
    assert urls == ["https://httpbin.org/redirect/2"]


async def test_changes_carry_over(page: Page):
    await page.route(
        "https://httpbin.org/redirect/2",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    await page.goto("https://httpbin.org/redirect/2")
    echo = json.loads(await page.inner_text("body"))

    assert echo["headers"]["X-Test"] == "1"


async def test_redirect_chain(page: Page):
    chain = []

    async def record(response: Response):
        if response.request.resource_type == "document":
            chain.append((response.status, response.url))

    page.on("response", record)

    await page.goto("https://httpbin.org/redirect/2")

    assert chain == [
        (302, "https://httpbin.org/redirect/2"),
        (302, "https://httpbin.org/relative-redirect/1"),
        (200, "https://httpbin.org/get"),
    ]
