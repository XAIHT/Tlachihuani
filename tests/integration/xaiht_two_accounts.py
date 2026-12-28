# Tlachihuani — Angela López Mendoza · XAIHT
"""Visible check: two people with different xaiht.org accounts use one PC at the same time.

Start web-app/scripts/rc-multiuser-server.ts first. Alice opens the real page on a computer and Bob
on a phone. XT's real window connects first Alice's key and then Bob's. Both must stay online for
longer than the website needs to notice a lost computer, and each must get their own answers.
Google sign-in, Remote-Controller, Tlamatini and a physical phone are outside this check.
"""
from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time
import urllib.request

from playwright.sync_api import expect, sync_playwright

ROOT = Path(__file__).resolve().parents[2]
ANDROID = "Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Mobile Safari/537.36"
ALICE, BOB = "alice@qa.example.test", "bob@qa.example.test"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", default="http://127.0.0.1:8097")
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--configuration", default="Release")
    parser.add_argument("--hold", type=int, default=70, help="Seconds both must stay online; the website needs up to 65 to notice a loss.")
    args = parser.parse_args()
    if not re.fullmatch(r"http://127\.0\.0\.1:\d+", args.base):
        parser.error("Use the isolated loopback server.")
    with urllib.request.urlopen(args.base + "/__qa/health", timeout=5) as response:
        if json.load(response).get("database") != "memory":
            raise SystemExit("Refusing: this is not the isolated test server.")
    output = args.output.resolve()
    output.mkdir(parents=True)
    scratch, exchange = output / "scratch", output / "scratch" / "exchange"
    exchange.mkdir(parents=True)
    env = {**os.environ, "PYTHONDONTWRITEBYTECODE": "1", "TLACHIHUANI_USER_DIR": str(scratch / "user"),
           **{name: str(scratch) for name in ("TEMP", "TMP", "TLAMATINI_TEMP")}}
    results, errors = [], []

    def check(label, passed, detail=None):
        results.append({"label": label, "passed": bool(passed), "detail": detail})
        print(time.strftime("%H:%M:%S ") + ("PASS " if passed else "FAIL ") + label, flush=True)
        if not passed:
            raise AssertionError(f"{label}: {detail}")

    def photo(name):
        done = subprocess.run([sys.executable, "-B", str(ROOT / "tests/integration/rc_shoter_photo.py"), str(output), name + ".png"], env=env, timeout=40)
        check(f"Shoter photo {name}", done.returncode == 0 and (output / (name + ".png")).is_file())

    def window():
        for _ in range(20):
            try:
                return json.loads((exchange / "window.json").read_text(encoding="utf-8"))
            except (OSError, ValueError):
                time.sleep(0.1)
        raise AssertionError("XT's window does not answer.")

    steps = 0

    def step(**what):
        nonlocal steps
        temporary = exchange / "step.tmp"
        temporary.write_text(json.dumps(what), encoding="utf-8")
        temporary.replace(exchange / "step.json")
        steps += 1
        wait(lambda: window()["done"] == steps, f"XT did: {what['do']}")

    def wait(ready, label, seconds=30):
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            if ready():
                return check(label, True)
            if xt.poll() is not None:
                break
            alice.wait_for_timeout(250)
        check(label, False, window())

    def online(*emails):
        accounts = window()["accounts"]
        return [a["email"] for a in accounts] == list(emails) and all(a["state"] == "online" for a in accounts)

    def person(browser, name, **options):
        context = browser.new_context(**options)
        page = context.new_page()
        page.set_default_timeout(10000)
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.goto(f"{args.base}/__qa/persona/{name}?lang=en")
        expect(page.get_by_test_id("rc-page")).to_be_visible(timeout=15000)
        return page

    def new_key(page, name):
        page.locator("#rc-new-name").fill(name)
        page.get_by_role("button", name="Create key").click()
        key = page.get_by_test_id("rc-new-key-value").inner_text()
        page.get_by_role("button", name="I pasted it", exact=True).click()
        return key

    def card(page):
        return page.get_by_test_id("rc-computers").locator("li")

    def ask(page, text, user):
        expect(page.locator("#chat-account")).to_have_value(f"{user:032x}", timeout=40000)
        page.locator("#chat-prompt").fill(text)
        page.get_by_test_id("rc-prompt-send").click()
        expect(page.get_by_test_id("rc-answer").last).to_have_text(f"Answer for user {user}: {text}", timeout=20000)

    xt = subprocess.Popen([str(ROOT / f"tests/Tlachihuani.Checks/bin/{args.configuration}/net10.0-windows/Tlachihuani.Checks.exe"),
                           "--xaiht-links-window", str(exchange), args.base], env=env)
    try:
        with sync_playwright() as playwright:
            browser = playwright.chromium.launch(channel="chrome", headless=False, args=["--window-size=780,900", "--window-position=890,10"])
            phones = playwright.chromium.launch(channel="chrome", headless=False, args=["--window-size=500,900", "--window-position=2700,20"])
            admin = person(browser, "admin", viewport={"width": 760, "height": 780})
            admin.get_by_role("button", name="Manage remote access", exact=True).click()
            row = admin.locator("#rc-admin-content li").filter(has_text=ALICE)
            row.get_by_role("button", name="Approve", exact=True).click()
            expect(row).to_contain_text("Approved")
            admin.context.close()

            alice = person(browser, "alice", viewport={"width": 760, "height": 780})
            step(do="connect", key=new_key(alice, "Alice computer"))
            wait(lambda: online(ALICE), "Alice, on the computer, is connected in XT")
            expect(card(alice)).to_have_attribute("data-online", "true", timeout=15000)
            check("Alice's page says Online", True)
            photo("1-alice-connected")

            bob = person(phones, "bob", viewport={"width": 390, "height": 760}, user_agent=ANDROID, has_touch=True, is_mobile=True)
            step(do="connect", key=new_key(bob, "Bob phone"))
            wait(lambda: online(ALICE, BOB), "Bob, on the phone, is connected in XT and Alice is still connected")
            expect(card(bob)).to_have_attribute("data-online", "true", timeout=15000)
            began, shown = time.monotonic(), 0
            while time.monotonic() - began < args.hold:
                states = [card(page).get_attribute("data-online") for page in (alice, bob)]
                if states != ["true", "true"] or not online(ALICE, BOB):
                    check("Both stay online", False, {"pages": states, "xt": window()})
                if time.monotonic() - began >= shown:
                    print(time.strftime("%H:%M:%S ") + f"both online · {int(time.monotonic() - began)} of {args.hold} s", flush=True)
                    shown += 10
                alice.wait_for_timeout(1000)
            check(f"Both stayed online for {args.hold} seconds, on the pages and in XT", True)
            step(do="layout")

            ask(alice, "hello from the computer", 9102)
            ask(bob, "hello from the phone", 9103)
            ask(alice, "are you still there?", 9102)
            check("Each person got their own answers", all("Answer for user " + other not in page.locator("body").inner_text()
                                                            for page, other in ((alice, "9103"), (bob, "9102"))))
            for page in (alice, bob):
                page.get_by_test_id("rc-computers").scroll_into_view_if_needed()
            photo("2-both-connected")

            step(do="connect", key=new_key(bob, "Bob new key"))
            wait(lambda: online(ALICE, BOB), "A newer key of Bob replaces only Bob's earlier one")
            expect(card(bob)).to_have_count(1, timeout=45000)
            expect(card(bob)).to_contain_text("Bob new key")
            check("Bob's old connection erased itself on the website; Alice's is untouched", card(alice).get_attribute("data-online") == "true" and card(alice).count() == 1)

            step(do="disconnect", name=BOB)
            wait(lambda: online(ALICE), "Disconnecting Bob leaves Alice connected")
            ask(alice, "and now?", 9102)
            photo("3-alice-stays")
            check("No JavaScript errors", not errors, errors)
            step_file = exchange / "step.json"
            step_file.write_text('{"do": "stop"}', encoding="utf-8")
            check("XT's window closed cleanly", xt.wait(20) == 0)
            browser.close()
            phones.close()
    except Exception as error:  # Reported below with its own exit code.
        results.append({"label": "Finished without a problem", "passed": False, "detail": f"{type(error).__name__}: {error}"})
        print("FAIL " + str(error), flush=True)
        subprocess.run([sys.executable, "-B", str(ROOT / "tests/integration/rc_shoter_photo.py"), str(output), "failure.png"], env=env, timeout=40)
    finally:
        if xt.poll() is None:
            xt.terminate()
    passed = all(item["passed"] for item in results)
    (output / "results.json").write_text(json.dumps({"passed": passed, "checks": results}, indent=2, ensure_ascii=False), encoding="utf-8")
    print(("ALL PASS " if passed else "NOT PASSED ") + str(output), flush=True)
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
