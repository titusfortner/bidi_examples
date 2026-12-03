from playwright.async_api import BrowserContext, Page, Route

CALL_DATA_URL = "fetch('data:text/plain,hello').then(response => response.text())"


async def test_iframe(context: BrowserContext, page: Page):
    urls = []

    async def record(route: Route):
        urls.append(route.request.url)
        await route.fallback()

    await context.route("**/*", record)

    await page.goto("https://the-internet.herokuapp.com/nested_frames")

    assert "https://the-internet.herokuapp.com/frame_top" in urls
    assert "https://the-internet.herokuapp.com/frame_left" in urls


async def test_popup(context: BrowserContext, page: Page):
    urls = []

    async def record(route: Route):
        urls.append(route.request.url)
        await route.fallback()

    await context.route("**/*", record)

    await page.goto("https://the-internet.herokuapp.com/windows")
    async with context.expect_page() as popup:
        await page.get_by_text("Click Here").click()
    await (await popup.value).wait_for_load_state()

    assert "https://the-internet.herokuapp.com/windows/new" in urls


async def test_data_url(context: BrowserContext, page: Page):
    urls = []

    async def record(route: Route):
        urls.append(route.request.url)
        await route.fallback()

    await context.route("**/*", record)

    await page.goto("https://the-internet.herokuapp.com/windows")
    text = await page.evaluate(CALL_DATA_URL)

    assert text == "hello"
    assert not any(url.startswith("data:") for url in urls)
