from playwright.sync_api import Page, Response


def test_unanswered(page: Page):
    challenges = []

    def record_challenge(response: Response):
        if response.status == 401 and "www-authenticate" in response.headers:
            challenges.append(response.url)

    page.on("response", record_challenge)

    page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert challenges == ["https://the-internet.herokuapp.com/basic_auth"]
    assert "Congratulations!" not in page.inner_text("body")
