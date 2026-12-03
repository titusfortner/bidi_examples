from playwright.sync_api import Page, expect

CALL_GET = "fetch('/get').then(response => response.status)"


def test_mock_first_call(page: Page):
    page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}]),
        times=1,
    )

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    page.reload()
    expect(page.get_by_text("Strawberry")).to_be_visible()


def test_fail_then_succeed(page: Page):
    page.route("https://httpbin.org/get", lambda route: route.fulfill(status=503), times=1)

    page.goto("https://httpbin.org/html")
    first = page.evaluate(CALL_GET)
    second = page.evaluate(CALL_GET)

    assert first == 503
    assert second == 200
