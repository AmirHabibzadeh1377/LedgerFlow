import { test, expect } from "@playwright/test";
import { readFile } from "node:fs/promises";
import { spawn } from "node:child_process";
import { createHmac, randomUUID } from "node:crypto";
import { createInterface } from "node:readline";

function otp(secret: string) {
  const bits = Array.from(secret.replace(/=+$/, ""), (c) =>
    "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".indexOf(c).toString(2).padStart(5, "0"),
  ).join("");
  const key = Buffer.from(bits.match(/.{8}/g)!.map((s) => parseInt(s, 2)));
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30000)));
  const hash = createHmac("sha1", key).update(counter).digest();
  return String(
    (hash.readUInt32BE(hash[19] & 15) & 0x7fffffff) % 1000000,
  ).padStart(6, "0");
}
if (
  process.env.LEDGER_STAFF_TEST === "1" &&
  process.env.BASE_URL === "https://localhost:8443"
)
  for (const role of [
    "Analyst",
    "Admin",
    "Auditor",
    "Finance",
    "Risk",
    "Simulator",
    "SuperAdmin",
  ]) {
    test("scoped dashboard " + role, async ({ page }) => {
      test.setTimeout(90000);
      const local =
        role === "SuperAdmin" && process.env.LEDGER_LOCAL_REVIEW === "1";
      const email = local
          ? "superadmin@example.invalid"
          : randomUUID() + "@example.invalid",
        password = local
          ? process.env.LEDGER_LOCAL_PASSWORD!
          : randomUUID() + "!aA";
      let secret = "";
      if (!local) {
        const child = spawn(
          "docker",
          [
            "compose",
            "exec",
            "-T",
            "api",
            "dotnet",
            "LedgerFlow.Api.dll",
            "enroll",
            role,
            email,
          ],
          { cwd: "../../deploy", windowsHide: true },
        );
        const exit = new Promise((resolve) => child.on("close", resolve));
        createInterface({ input: child.stdout }).on("line", (line) => {
          if (line.includes("otpauth://")) {
            secret = new URL(
              line.slice(line.indexOf("otpauth://")),
            ).searchParams.get("secret")!;
            child.stdin.end(otp(secret) + "\n");
          }
        });
        child.stdin.write(password + "\n");
        expect(await exit).toBe(0);
      }
      await page.goto("/Login");
      await page.locator("[type=email]").fill(email);
      await page.locator("[type=password]").fill(password);
      await page.locator("form button").click();
      await page.locator("#otp-help").waitFor();
      await page
        .locator("[autocomplete=one-time-code]")
        .fill(local ? process.env.LEDGER_LOCAL_CODE! : otp(secret));
      await page.locator("form button").click();
      const board = page.locator("lf-overview");
      await expect(board).toBeVisible();
      await expect(board.locator("progress")).toHaveCount(0, {
        timeout: 15000,
      });
      await expect(board.locator(".bad")).toHaveCount(0);
      await expect(board.locator(".health span:not(.down)")).toHaveCount(4);
      await expect(board.locator(".slot")).toHaveCount(
        role === "Analyst" || role === "SuperAdmin" ? 7 : 0,
      );
      if (role === "SuperAdmin") {
        const tiles = page.locator(".modules a");
        await expect(tiles).toHaveCount(15);
        const paths = await tiles.evaluateAll((links) =>
          links.map((a) => a.getAttribute("href")!),
        );
        expect(new Set(paths).size).toBe(15);
        for (const path of paths) {
          await page.locator('.modules a[href="' + path + '"]').click();
          await expect(page).toHaveURL(new RegExp(path + "$"));
          await expect(page.locator("main h1")).not.toHaveText("داشبورد مالی");
          await expect(page.locator("main [role=status]")).not.toContainText(
            "در حال بررسی",
          );
          await expect(page.locator("main [role=status] .bad")).toHaveCount(0);
          if (path === "/RiskCenter")
            await expect(board.locator(".slot")).toHaveCount(7);
          if (path === "/Settings") {
            await page.getByLabel("ارز پیش‌فرض").selectOption("USD");
            await page.getByText("ذخیره تنظیمات").click();
          }
          await page.locator('aside a[href="/"]').click();
          await expect(tiles).toHaveCount(15);
        }
        await expect(page.getByLabel("ارز گزارش")).toHaveValue("USD");
        await expect(board.locator("progress")).toHaveCount(0);
        await expect(board.locator(".bad")).toHaveCount(0);
      }
      if (role === "Analyst") {
        await page.screenshot({
          fullPage: true,
          path: "../../.local/analyst.png",
        });
        await page.getByLabel("دوره گزارش").selectOption("30");
        await expect(board.locator(".slot")).toHaveCount(30);
        await page.getByLabel("ارز گزارش").selectOption("USD");
        await expect(board.locator(".slot")).toHaveCount(30);
        await expect(board.locator(".bad")).toHaveCount(0);
        const download = page.waitForEvent("download");
        await page.getByText("دریافت CSV").click();
        const csv = await download;
        expect(csv.suggestedFilename()).toBe("transactions.csv");
        expect(await csv.failure()).toBeNull();
        expect(await readFile(await csv.path(), "utf8")).toContain(
          "id,type,status,currency,amountMinor,reference,createdAt,postedAt",
        );
        await csv.delete();
      }
      if (role === "Admin")
        await expect(
          board.getByText("کاربران جدید", { exact: false }),
        ).toBeVisible();
      if (role === "Admin") {
        await board.locator('a[href="/ListUsers"]').click();
        await expect(page.locator("tbody tr").first()).toBeVisible();
        await page.getByLabel("جست‌وجو", { exact: true }).fill(email);
        await expect(page.locator("tbody tr")).toHaveCount(1);
        await page.locator("tbody button").first().click();
        await expect(
          page.locator("main section .row").getByText(email, { exact: true }),
        ).toBeVisible();
        await expect(page.locator("main section button")).toHaveCount(0);
      }
      if (role === "Simulator") {
        await expect(
          board.getByText("واریزهای منتظر نتیجه", { exact: false }),
        ).toBeVisible();
        await board.getByText("بررسی مورد").first().click();
        await expect(page.locator(".review")).toBeVisible();
        await expect(page.locator("form input[readonly]")).toHaveCount(2);
        await expect(page.locator("form select")).toHaveValue("");
        await page.getByText("بازگشت بدون ثبت").click();
        await expect(board).toBeVisible();
        await expect(board.locator("progress")).toHaveCount(0);
      }
      if (role === "Finance")
        await expect(
          board.getByText("نیازمند تأیید یا اجرا", { exact: false }),
        ).toBeVisible();
      if (role === "Auditor")
        await expect(board.getByText("اختلاف تراز")).toBeVisible();
      await page.setViewportSize({ width: 390, height: 844 });
      expect(
        await page.evaluate(() => document.documentElement.scrollWidth),
      ).toBeLessThanOrEqual(390);
      await page.locator("header button").click();
      await expect(page.locator("[type=email]")).toBeVisible();
    });
  }
