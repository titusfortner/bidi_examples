"""How Playwright Python runs network handlers: one at a time or overlapping, under the sync and async APIs.

Each load starts its own browser, registers a route handler (intercept) or a response listener (observe) that
does some work per request, and loads a control page served by `dotnet run benchmark.cs -- --serve`.

Work, per request:
  blocking-<t>    time.sleep, as any synchronous call (an HTTP client, a database) would block
  awaited-<t>     await asyncio.sleep (async API)
  playwright-<t>  page.wait_for_timeout, a wait inside a Playwright call (sync API)

java/playwright/BenchmarkHandlers.java and javascript/benchmark_handlers.js are its ports and write the same rows.

Usage:
    python benchmark_handlers.py [rounds] [--chrome <binary>] [--data <dir>]
    python benchmark_handlers.py --report <file or directory> ...   prints the table for rows of any of the three
"""

import argparse
import asyncio
import csv
import datetime
import os
import random
import statistics
import time
from pathlib import Path

CONTROL = "http://127.0.0.1:8740/control"
CASES = [
    (api, mode, page, work)
    for api, works in (
        ("sync", ["blocking", "playwright"]),
        ("async", ["blocking", "awaited"]),
    )
    for page, duration in (("burst/10", "1s"), ("burst/200", "20ms"))
    for mode, kinds in (("baseline", [None]), ("intercept", works), ("observe", works))
    for work in [kind and f"{kind}-{duration}" for kind in kinds]
]
COLUMNS = ["run", "round", "api", "mode", "page", "work", "load_ms", "navigated_ms", "next_command_ms", "finish_ms",
           "called", "returned", "max_open", "max_working", "page_requests", "playwright", "browser_version"]
QUIET_S, LIMIT_S = 1.0, 240.0


def seconds(work):
    value = work.rsplit("-", 1)[1]
    return int(value[:-2]) / 1000 if value.endswith("ms") else int(value[:-1])


class Tally:
    """Open handlers have been called and not returned; working ones are inside their work."""

    def __init__(self):
        self.called = self.returned = self.open = self.max_open = self.working = self.max_working = 0
        self.finished = None

    def enter(self):
        self.called += 1
        self.open += 1
        self.max_open = max(self.max_open, self.open)

    def leave(self):
        self.open -= 1
        self.returned += 1
        self.finished = time.time() * 1000

    def start_work(self):
        self.working += 1
        self.max_working = max(self.max_working, self.working)

    def end_work(self):
        self.working -= 1


def row(tally, page_facts, navigated, next_command, **values):
    origin = page_facts["timeOrigin"]
    return values | {
        "load_ms": round(page_facts["loadEventEnd"], 1),
        "navigated_ms": round(navigated - origin, 1),
        "next_command_ms": round(next_command - origin, 1),
        "finish_ms": "" if tally.finished is None else round(tally.finished - origin, 1),
        "called": tally.called, "returned": tally.returned, "max_open": tally.max_open,
        "max_working": tally.max_working,
        "page_requests": page_facts["requests"], "browser_version": page_facts["version"],
    }


READ_PAGE = """() => {
    const timing = performance.getEntriesByType('navigation')[0];
    return { timeOrigin: performance.timeOrigin, loadEventEnd: timing.loadEventEnd,
             requests: 1 + performance.getEntriesByType('resource').length,
             version: navigator.userAgent.match(/Chrome\\/(\\S+)/)?.[1] };
}"""


def load_sync(chrome, mode, page_path, work):
    from playwright.sync_api import sync_playwright

    tally = Tally()
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(executable_path=chrome)
        page = browser.new_page()

        def do():
            tally.start_work()
            if work.startswith("blocking"):
                time.sleep(seconds(work))
            else:
                page.wait_for_timeout(seconds(work) * 1000)
            tally.end_work()

        def on_route(route):
            tally.enter()
            try:
                do()
                route.continue_()
            finally:
                tally.leave()

        def on_response(_):
            tally.enter()
            try:
                do()
            finally:
                tally.leave()

        if mode == "intercept":
            page.route("**/*", on_route)
        elif mode == "observe":
            page.on("response", on_response)
        page.goto(f"{CONTROL}/{page_path}")
        navigated = time.time() * 1000
        page.title()
        next_command = time.time() * 1000
        started, quiet, last = time.monotonic(), time.monotonic(), -1
        while time.monotonic() - quiet < QUIET_S:
            if time.monotonic() - started > LIMIT_S:
                raise RuntimeError(f"handlers still running after {LIMIT_S} s")
            if tally.called != last or tally.returned < tally.called:
                last, quiet = tally.called, time.monotonic()
            page.wait_for_timeout(50)
        facts = page.evaluate(READ_PAGE)
        browser.close()
    return tally, facts, navigated, next_command


async def load_async(chrome, mode, page_path, work):
    from playwright.async_api import async_playwright

    tally = Tally()
    async with async_playwright() as playwright:
        browser = await playwright.chromium.launch(executable_path=chrome)
        page = await browser.new_page()

        async def do():
            tally.start_work()
            if work.startswith("blocking"):
                time.sleep(seconds(work))
            else:
                await asyncio.sleep(seconds(work))
            tally.end_work()

        async def on_route(route):
            tally.enter()
            try:
                await do()
                await route.continue_()
            finally:
                tally.leave()

        async def on_response(_):
            tally.enter()
            try:
                await do()
            finally:
                tally.leave()

        if mode == "intercept":
            await page.route("**/*", on_route)
        elif mode == "observe":
            page.on("response", on_response)
        await page.goto(f"{CONTROL}/{page_path}")
        navigated = time.time() * 1000
        await page.title()
        next_command = time.time() * 1000
        started, quiet, last = time.monotonic(), time.monotonic(), -1
        while time.monotonic() - quiet < QUIET_S:
            if time.monotonic() - started > LIMIT_S:
                raise RuntimeError(f"handlers still running after {LIMIT_S} s")
            if tally.called != last or tally.returned < tally.called:
                last, quiet = tally.called, time.monotonic()
            await asyncio.sleep(0.05)
        facts = await page.evaluate(READ_PAGE)
        await browser.close()
    return tally, facts, navigated, next_command


def summarize(rows):
    apis, pages, modes, kinds = ["sync", "async", "node", "java"], ["burst/10", "burst/200"], ["baseline", "intercept", "observe"], \
        ["", "blocking", "awaited", "playwright"]

    def order(key):
        api, mode, page_path, work = key
        rank = lambda values, value: values.index(value) if value in values else len(values)
        return rank(apis, api), rank(pages, page_path), rank(modes, mode), rank(kinds, work.split("-")[0]), key

    versions = sorted({(r["api"], r["playwright"]) for r in rows}, key=lambda pair: order((pair[0], "", "", "")))
    print("playwright: " + ", ".join(f"{api} {version}" for api, version in versions))
    print(f"{'api':6} {'mode':10} {'page':10} {'work':16} {'loads':>5} {'load ms':>16} {'next command ms':>18}"
          f" {'finish ms':>18} {'handlers':>9} {'max open':>9} {'max working':>12}")
    for api, mode, page_path, work in sorted({(r["api"], r["mode"], r["page"], r["work"]) for r in rows}, key=order):
        loads = [r for r in rows if (r["api"], r["mode"], r["page"], r["work"]) == (api, mode, page_path, work)]

        def spread(name):
            values = [float(r[name]) for r in loads if r[name] != ""]
            return f"{statistics.median(values):7.0f} [{min(values):.0f}-{max(values):.0f}]" if values else "-"

        handlers = statistics.median(int(r["called"]) for r in loads)
        opened = sorted({int(r["max_open"]) for r in loads})
        working = sorted({int(r["max_working"]) for r in loads})
        print(f"{api:6} {mode:10} {page_path:10} {work or '-':16} {len(loads):5} {spread('load_ms'):>16}"
              f" {spread('next_command_ms'):>18} {spread('finish_ms'):>18} {handlers:9.0f}"
              f" {','.join(map(str, opened)):>9} {','.join(map(str, working)):>12}")


def report(paths):
    files = [file for path in map(Path, paths) for file in (sorted(path.rglob("*.tsv")) if path.is_dir() else [path])]
    rows = [r for file in files for r in csv.DictReader(file.open(newline=""), delimiter="\t")]
    if not rows:
        raise SystemExit(f"no rows in {', '.join(paths)}")
    summarize(rows)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("rounds", nargs="?", type=int, default=5)
    parser.add_argument("--chrome", default=os.environ.get("BENCHMARK_CHROME"))
    parser.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / ".local" / "research"
                                              / "network-handler-perf-data" / "handlers"))
    parser.add_argument("--report", nargs="+", metavar="PATH")
    args = parser.parse_args()
    if args.report:
        report(args.report)
        return
    if not args.chrome or not Path(args.chrome).exists():
        parser.error("set BENCHMARK_CHROME (or --chrome) to a Chrome for Testing binary")

    from importlib.metadata import version
    run = f"{datetime.datetime.now(datetime.UTC):%Y%m%d-%H%M%S}-{args.rounds}r"
    path = Path(args.data) / f"{run}-python.tsv"
    path.parent.mkdir(parents=True, exist_ok=True)
    print(f"run {run}: Playwright {version('playwright')}, {args.chrome}, rows to {path}")
    rows = []
    with path.open("w", newline="") as file:
        writer = csv.DictWriter(file, COLUMNS, delimiter="\t")
        writer.writeheader()
        for round_number in range(1, args.rounds + 1):
            cases = CASES[:]
            random.Random(round_number).shuffle(cases)
            for api, mode, page_path, work in cases:
                clock = time.monotonic()
                load = load_sync if api == "sync" else lambda *a: asyncio.run(load_async(*a))
                tally, facts, navigated, next_command = load(args.chrome, mode, page_path, work or "")
                values = row(tally, facts, navigated, next_command, run=run, round=round_number, api=api, mode=mode,
                             page=page_path, work=work or "", playwright=version("playwright"))
                writer.writerow(values)
                file.flush()
                rows.append(values)
                print(f"round {round_number}/{args.rounds} {api:5} {mode:9} {page_path:9} {work or '-':15}"
                      f" load {values['load_ms']:7.0f} ms, finish {values['finish_ms'] or '-':>8},"
                      f" max open {tally.max_open}, max working {tally.max_working}, {time.monotonic() - clock:5.1f} s")
    print()
    summarize(rows)


if __name__ == "__main__":
    main()
