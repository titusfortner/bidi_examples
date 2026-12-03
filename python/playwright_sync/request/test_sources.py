from playwright.sync_api import BrowserContext, Page, Route

CALL_DATA_URL = "fetch('data:text/plain,hello').then(response => response.text())"


def test_iframe(context: BrowserContext, page: Page):
    urls = []

    def record(route: Route):
        urls.append(route.request.url)
        route.fallback()

    context.route("**/*", record)

    page.goto("https://the-internet.herokuapp.com/nested_frames")

    assert "https://the-internet.herokuapp.com/frame_top" in urls
    assert "https://the-internet.herokuapp.com/frame_left" in urls


def test_popup(context: BrowserContext, page: Page):
    urls = []

    def record(route: Route):
        urls.append(route.request.url)
        route.fallback()

    context.route("**/*", record)

    page.goto("https://the-internet.herokuapp.com/windows")
    with context.expect_page() as popup:
        page.get_by_text("Click Here").click()
    popup.value.wait_for_load_state()

    assert "https://the-internet.herokuapp.com/windows/new" in urls


def test_data_url(context: BrowserContext, page: Page):
    urls = []

    def record(route: Route):
        urls.append(route.request.url)
        route.fallback()

    context.route("**/*", record)

    page.goto("https://the-internet.herokuapp.com/windows")
    text = page.evaluate(CALL_DATA_URL)

    assert text == "hello"
    assert not any(url.startswith("data:") for url in urls)
