from pathlib import Path

from playwright.async_api import Page


async def test_read_json(page: Page):
    async with page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as response:
        await page.goto("https://demo.playwright.dev/api-mocking/")

    fruits = await (await response.value).json()

    assert any(fruit["name"] == "Strawberry" for fruit in fruits)


async def test_save_image(page: Page, tmp_path: Path):
    response = await page.goto("https://httpbin.org/image/png")
    image = tmp_path / "image.png"
    image.write_bytes(await response.body())

    assert image.read_bytes()[:4] == bytes([0x89, 0x50, 0x4E, 0x47])
