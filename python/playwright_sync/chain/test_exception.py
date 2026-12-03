import pytest
from playwright.sync_api import Page, Route

CALL_HEADERS = (
    "Promise.race([fetch('/headers').then(() => 'resolved', () => 'rejected'), "
    "new Promise(resolve => setTimeout(() => resolve('pending'), 2000))])"
)


def test_handler_raises(page: Page):
    ran = []

    def record(route: Route):
        ran.append(route.request.url)
        route.continue_()

    def fail(route: Route):
        raise RuntimeError("handler failed")

    page.goto("https://httpbin.org/html")
    page.route("https://httpbin.org/headers", record)
    page.route("https://httpbin.org/headers", fail)

    result = page.evaluate(CALL_HEADERS)

    assert result == "pending"
    assert ran == []
    with pytest.raises(RuntimeError, match="handler failed"):
        page.title()
