from playwright.sync_api import Page


def test_cancel(page: Page):
    page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert page.inner_text("body") == "Not authorized"
