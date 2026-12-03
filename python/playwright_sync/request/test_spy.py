from playwright.sync_api import Page, Request, expect

CALL_HEADERS = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


def test_called(page: Page):
    requests = []
    page.on("request", lambda request: requests.append(request))

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Strawberry")).to_be_visible()

    assert any(request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits" for request in requests)


def test_called_times(page: Page):
    requests = []
    page.on("request", lambda request: requests.append(request))

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Strawberry")).to_be_visible()
    for _ in range(2):
        page.reload()
        expect(page.get_by_text("Strawberry")).to_be_visible()

    fruits = [request for request in requests if request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits"]
    assert len(fruits) == 3


def test_never_called(page: Page):
    requests = []
    page.on("request", lambda request: requests.append(request))

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Strawberry")).to_be_visible()

    assert not any(
        request.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits" and request.method == "POST"
        for request in requests
    )


def test_called_with_header(page: Page):
    requests = []

    def record(request: Request):
        if request.url == "https://httpbin.org/headers":
            requests.append(request)

    page.on("request", record)

    page.goto("https://httpbin.org/html")
    page.evaluate(CALL_HEADERS)

    assert requests[0].headers["x-app-version"] == "1.0"
