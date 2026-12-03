# Python Playwright (async)

Scenarios from [cases/network.md](../../cases/network.md), laid out as
[CONVENTIONS.md](../../CONVENTIONS.md) describes, using Playwright's async API.

```bash
pip install -r requirements.txt
```

```bash
playwright install
```

```bash
pytest request/test_headers.py
```

`BROWSER` picks `chromium` (the default), `firefox` or `webkit`. Browsers run headless unless
`HEADED` is set.
