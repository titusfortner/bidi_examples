from playwright.sync_api import Page, expect


def test_exchange_log(page: Page):
    finished = []
    page.on("requestfinished", lambda request: finished.append(request))

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Strawberry")).to_be_visible()

    log = [(request.method, request.url, request.response().status) for request in finished]
    assert ("GET", "https://demo.playwright.dev/api-mocking/", 200) in log
    assert ("GET", "https://demo.playwright.dev/api-mocking/api/v1/fruits", 200) in log
