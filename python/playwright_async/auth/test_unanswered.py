from playwright.async_api import Page, Response


async def test_unanswered(page: Page):
    challenges = []

    async def record_challenge(response: Response):
        if response.status == 401 and "www-authenticate" in response.headers:
            challenges.append(response.url)

    page.on("response", record_challenge)

    await page.goto("https://the-internet.herokuapp.com/basic_auth")

    assert challenges == ["https://the-internet.herokuapp.com/basic_auth"]
    assert "Congratulations!" not in await page.inner_text("body")
