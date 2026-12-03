from playwright.sync_api import Browser


def test_digest(browser: Browser):
    context = browser.new_context(http_credentials={"username": "admin", "password": "admin"})
    page = context.new_page()

    page.goto("https://the-internet.herokuapp.com/digest_auth")

    assert "Congratulations!" in page.inner_text("body")
