from pathlib import Path

from playwright.async_api import Page


async def test_save_image(page: Page, tmp_path: Path):
    response = await page.goto("https://httpbin.org/image/png")
    image = tmp_path / "image.png"
    image.write_bytes(await response.body())

    assert image.read_bytes()[:4] == bytes([0x89, 0x50, 0x4E, 0x47])
