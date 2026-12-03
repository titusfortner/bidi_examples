from playwright.sync_api import Page, Response


def test_status_and_headers(page: Page):
    responses = []

    def record(response: Response):
        if response.url == "https://httpbin.org/response-headers?X-Demo=1":
            responses.append((response.status, response.headers))

    page.on("response", record)

    page.goto("https://httpbin.org/response-headers?X-Demo=1")

    status, headers = responses[0]
    assert status == 200
    assert headers["x-demo"] == "1"


def test_collect_errors(page: Page):
    errors = []

    def record(response: Response):
        if response.status >= 400:
            errors.append((response.status, response.url))

    page.on("response", record)

    page.goto("https://the-internet.herokuapp.com/broken_images")

    assert (404, "https://the-internet.herokuapp.com/asdf.jpg") in errors
    assert (404, "https://the-internet.herokuapp.com/hjkl.jpg") in errors
