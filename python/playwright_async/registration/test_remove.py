import asyncio

from playwright.async_api import Error, Page, Route, expect


async def test_remove_handler(page: Page):
    mock = await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}]),
    )

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    await mock.close()
    await page.reload()
    await expect(page.get_by_text("Strawberry")).to_be_visible()


async def test_clear_handlers(page: Page):
    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}]),
    )
    await page.route("**/*.css", lambda route: route.abort())

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    await page.unroute_all()
    await page.reload()
    await expect(page.get_by_text("Strawberry")).to_be_visible()


async def test_remove_while_in_flight(page: Page):
    in_flight = asyncio.Event()
    removed = asyncio.Event()
    errors = []

    async def held_mock(route: Route):
        in_flight.set()
        await removed.wait()
        try:
            await route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}])
        except Error as error:
            errors.append(error)

    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", held_mock)

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await in_flight.wait()
    await page.unroute("https://demo.playwright.dev/api-mocking/api/v1/fruits", held_mock)
    await expect(page.get_by_text("Strawberry")).to_be_visible()

    removed.set()
    while not errors:
        await asyncio.sleep(0.1)
    assert "Route is already handled" in errors[0].message

    await page.reload()
    await expect(page.get_by_text("Strawberry")).to_be_visible()
