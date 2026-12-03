from playwright.sync_api import Page

CALL_DRIP = "fetch('/drip?numbytes=5&duration=2').then(() => null)"


def test_wait_until_finished(page: Page):
    page.goto("https://httpbin.org/html")

    with page.expect_request_finished(lambda request: "/drip" in request.url) as request:
        page.evaluate(CALL_DRIP)

    assert len(request.value.response().body()) == 5
