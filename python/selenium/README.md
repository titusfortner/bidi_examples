# Python Selenium

Scenarios from [cases/network.md](../../cases/network.md), laid out as
[CONVENTIONS.md](../../CONVENTIONS.md) describes. Selenium Python does not implement the decision
record yet, so each test holds the expected code as a commented block and is reported as an expected
failure (`XFAIL`).

```bash
pip install -r requirements.txt
```

```bash
pytest request/test_headers.py
```

`BROWSER` picks `chrome` (the default), `firefox` or `edge`. Browsers run headless unless `HEADED` is
set.
