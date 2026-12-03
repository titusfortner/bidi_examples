from playwright.sync_api import Browser


def test_origin_without_credentials(browser: Browser):
    context = browser.new_context(
        http_credentials={"username": "admin", "password": "admin", "origin": "https://the-internet.herokuapp.com"}
    )
    page = context.new_page()

    response = page.goto("https://httpbin.org/basic-auth/alice/wonderland")

    assert response.status == 401
