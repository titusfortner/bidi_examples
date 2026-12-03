from pathlib import Path

from playwright.sync_api import Page


def test_save_image(page: Page, tmp_path: Path):
    response = page.goto("https://httpbin.org/image/png")
    image = tmp_path / "image.png"
    image.write_bytes(response.body())

    assert image.read_bytes()[:4] == bytes([0x89, 0x50, 0x4E, 0x47])
