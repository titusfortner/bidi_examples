// The Java port of python/benchmark_handlers.py: per request, blocking work (Thread.sleep) or a wait inside a
// Playwright call (page.waitForTimeout), in a route handler or a response listener, on the control page.
//   java -cp <classpath> BenchmarkHandlers.java [rounds] [--data <dir>]
// Run from java/playwright with PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1, or Playwright.create() installs its own browsers.
import com.microsoft.playwright.Browser;
import com.microsoft.playwright.BrowserType;
import com.microsoft.playwright.Page;
import com.microsoft.playwright.Playwright;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.time.Instant;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Random;

public class BenchmarkHandlers {
    static final String CONTROL = "http://127.0.0.1:8740/control";
    static final String READ_PAGE = """
        () => {
            const timing = performance.getEntriesByType('navigation')[0];
            return { timeOrigin: performance.timeOrigin, loadEventEnd: timing.loadEventEnd,
                     requests: 1 + performance.getEntriesByType('resource').length,
                     version: navigator.userAgent.match(/Chrome\\/(\\S+)/)?.[1] };
        }""";
    static final List<String> COLUMNS = List.of("run", "round", "api", "mode", "page", "work", "load_ms", "navigated_ms",
        "next_command_ms", "finish_ms", "called", "returned", "max_open", "max_working", "page_requests", "playwright", "browser_version");

    record Case(String mode, String page, String work) {}

    static class Tally {
        int called, returned, open, maxOpen, working, maxWorking;
        Long finished;

        void enter() { called++; open++; maxOpen = Math.max(maxOpen, open); }

        void leave() { open--; returned++; finished = System.currentTimeMillis(); }
    }

    public static void main(String[] args) throws Exception {
        int rounds = 5;
        Path data = Path.of("..", "..", ".local", "research", "network-handler-perf-data", "handlers");
        for (int i = 0; i < args.length; i++) {
            if (args[i].equals("--data")) data = Path.of(args[++i]);
            else rounds = Integer.parseInt(args[i]);
        }
        String chrome = System.getenv("BENCHMARK_CHROME");
        if (chrome == null || !Files.exists(Path.of(chrome))) throw new IllegalStateException("set BENCHMARK_CHROME to a Chrome for Testing binary");
        List<Case> cases = new ArrayList<>();
        for (String[] pageAndDuration : new String[][] {{"burst/10", "1s"}, {"burst/200", "20ms"}}) {
            cases.add(new Case("baseline", pageAndDuration[0], ""));
            for (String mode : List.of("intercept", "observe"))
                for (String kind : List.of("blocking", "playwright")) cases.add(new Case(mode, pageAndDuration[0], kind + "-" + pageAndDuration[1]));
        }
        String version = Playwright.class.getPackage().getImplementationVersion();
        String run = DateTimeFormatter.ofPattern("yyyyMMdd-HHmmss").withZone(ZoneOffset.UTC).format(Instant.now()) + "-" + rounds + "r";
        Files.createDirectories(data);
        Path out = data.resolve(run + "-java.tsv");
        Files.writeString(out, String.join("\t", COLUMNS) + "\n");
        System.out.println("run " + run + ": Playwright (Java) " + version + ", " + chrome + ", rows to " + out.toAbsolutePath());
        for (int round = 1; round <= rounds; round++) {
            List<Case> order = new ArrayList<>(cases);
            Collections.shuffle(order, new Random(round));
            for (Case c : order) {
                long clock = System.nanoTime();
                Map<String, Object> row = load(chrome, c);
                row.put("run", run);
                row.put("round", round);
                row.put("playwright", version);
                StringBuilder line = new StringBuilder();
                for (String column : COLUMNS) line.append(line.length() == 0 ? "" : "\t").append(row.getOrDefault(column, ""));
                Files.writeString(out, line + "\n", StandardOpenOption.APPEND);
                System.out.printf("round %d/%d java  %-9s %-9s %-15s load %7.0f ms, finish %8s, max open %s, max working %s, %5.1f s%n",
                    round, rounds, c.mode(), c.page(), c.work().isEmpty() ? "-" : c.work(), (double) row.get("load_ms"), row.get("finish_ms"),
                    row.get("max_open"), row.get("max_working"), (System.nanoTime() - clock) / 1e9);
            }
        }
    }

    static long milliseconds(String work) {
        String value = work.substring(work.indexOf('-') + 1);
        return value.endsWith("ms") ? Long.parseLong(value.replace("ms", "")) : Long.parseLong(value.replace("s", "")) * 1000;
    }

    static Map<String, Object> load(String chrome, Case c) throws InterruptedException {
        Tally tally = new Tally();
        try (Playwright playwright = Playwright.create()) {
            Browser browser = playwright.chromium().launch(new BrowserType.LaunchOptions().setExecutablePath(Path.of(chrome)));
            Page page = browser.newPage();
            Runnable work = () -> {
                tally.working++;
                tally.maxWorking = Math.max(tally.maxWorking, tally.working);
                if (c.work().startsWith("blocking")) {
                    try {
                        Thread.sleep(milliseconds(c.work()));
                    } catch (InterruptedException e) {
                        throw new IllegalStateException(e);
                    }
                } else {
                    page.waitForTimeout(milliseconds(c.work()));
                }
                tally.working--;
            };
            if (c.mode().equals("intercept")) {
                page.route("**/*", route -> {
                    tally.enter();
                    try {
                        work.run();
                        route.resume();
                    } finally {
                        tally.leave();
                    }
                });
            } else if (c.mode().equals("observe")) {
                page.onResponse(response -> {
                    tally.enter();
                    try {
                        work.run();
                    } finally {
                        tally.leave();
                    }
                });
            }
            page.navigate(CONTROL + "/" + c.page());
            long navigated = System.currentTimeMillis();
            page.title();
            long nextCommand = System.currentTimeMillis();
            long started = System.currentTimeMillis();
            long quiet = started;
            int last = -1;
            while (System.currentTimeMillis() - quiet < 1000) {
                if (System.currentTimeMillis() - started > 240_000) throw new IllegalStateException("handlers still running after 240 s");
                if (tally.called != last || tally.returned < tally.called) {
                    last = tally.called;
                    quiet = System.currentTimeMillis();
                }
                page.waitForTimeout(50);
            }
            @SuppressWarnings("unchecked")
            Map<String, Object> facts = (Map<String, Object>) page.evaluate(READ_PAGE);
            browser.close();
            double origin = ((Number) facts.get("timeOrigin")).doubleValue();
            Map<String, Object> row = new LinkedHashMap<>();
            row.put("api", "java");
            row.put("mode", c.mode());
            row.put("page", c.page());
            row.put("work", c.work());
            row.put("load_ms", round(((Number) facts.get("loadEventEnd")).doubleValue()));
            row.put("navigated_ms", round(navigated - origin));
            row.put("next_command_ms", round(nextCommand - origin));
            row.put("finish_ms", tally.finished == null ? "" : round(tally.finished - origin));
            row.put("called", tally.called);
            row.put("returned", tally.returned);
            row.put("max_open", tally.maxOpen);
            row.put("max_working", tally.maxWorking);
            row.put("page_requests", ((Number) facts.get("requests")).intValue());
            row.put("browser_version", facts.get("version"));
            return row;
        }
    }

    static double round(double value) {
        return Math.round(value * 10) / 10.0;
    }
}
