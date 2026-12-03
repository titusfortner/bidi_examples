from playwright.sync_api import Page


def test_wait_for_idle(page: Page):
    page.goto("https://demo.playwright.dev/api-mocking/", wait_until="networkidle")

    assert page.get_by_text("Strawberry").is_visible()
