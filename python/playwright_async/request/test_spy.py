from playwright.async_api import Page, Request, expect

CALL_HEADERS = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


async def test_called(page: Page):
    requests = []
    page.on("request", lambda request: requests.append(request))

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Strawberry")).to_be_visible()

    assert any(request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits" for request in requests)


async def test_called_times(page: Page):
    requests = []
    page.on("request", lambda request: requests.append(request))

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Strawberry")).to_be_visible()
    for _ in range(2):
        await page.reload()
        await expect(page.get_by_text("Strawberry")).to_be_visible()

    fruits = [request for request in requests if request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"]
    assert len(fruits) == 3


async def test_never_called(page: Page):
    requests = []
    page.on("request", lambda request: requests.append(request))

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Strawberry")).to_be_visible()

    assert not any(
        request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits" and request.method == "POST"
        for request in requests
    )


async def test_called_with_header(page: Page):
    requests = []

    async def record(request: Request):
        if request.url == "https://httpbin.org/headers":
            requests.append(request)

    page.on("request", record)

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_HEADERS)

    assert requests[0].headers["x-app-version"] == "1.0"
