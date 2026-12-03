from playwright.sync_api import Page, Response


def test_redirect_chain(page: Page):
    chain = []

    def record(response: Response):
        if response.request.resource_type == "document":
            chain.append((response.status, response.url))

    page.on("response", record)

    page.goto("https://httpbin.org/redirect/2")

    assert chain == [
        (302, "https://httpbin.org/redirect/2"),
        (302, "https://httpbin.org/relative-redirect/1"),
        (200, "https://httpbin.org/get"),
    ]
