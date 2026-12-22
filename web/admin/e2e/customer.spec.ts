import { test, expect } from "@playwright/test";
import { createHmac, randomUUID } from "node:crypto";
test("customer wallet and independent owner", async ({
  browser,
  page,
  baseURL,
}) => {
  const email = randomUUID() + "@example.invalid",
    password = "OnlySynthetic!42";
  await page.goto("/Register");
  await page.locator("input[type=email]").fill(email);
  await page.locator("input[type=password]").fill(password);
  await page.locator("form button").click();
  await expect(page.getByText("حساب ایجاد شد")).toBeVisible();
  await page.locator("input[type=email]").fill(email);
  await page.locator("input[type=password]").fill(password);
  await page.locator("form button").click();
  await page.locator(".add").click();
  const created = page.waitForResponse(
    (r) => r.url().endsWith("/wallets") && r.request().method() === "POST",
  );
  await page.locator("form button").click();
  const response = await created;
  expect(response.status()).toBe(201);
  const wallet = await response.json();
  await expect(page.getByText(wallet.id)).toBeVisible();
  const other = await browser.newContext({ baseURL, ignoreHTTPSErrors: true });
  const credentials = { email: randomUUID() + "@example.invalid", password };
  expect(
    (
      await other.request.post("/api/v1/auth/register", { data: credentials })
    ).status(),
  ).toBe(201);
  const login = await other.request.post("/api/v1/auth/login", {
    data: credentials,
  });
  const token = (await login.json()).accessToken;
  const denied = await other.request.get(
    "/api/v1/wallets/" + wallet.id + "/balance",
    { headers: { Authorization: "Bearer " + token } },
  );
  expect(denied.status()).toBe(404);
  await other.close();
});
test("T45 replay after lost response and reload", async ({ page }) => {
  const email = randomUUID() + "@example.invalid";
  await page.goto("/Register");
  for (let i = 0; i < 2; i++) {
    await page.locator("input[type=email]").fill(email);
    await page.locator("input[type=password]").fill("Synthetic!Test42");
    await page.locator("form button").click();
    if (i === 0) await expect(page.getByText("حساب ایجاد شد")).toBeVisible();
  }
  await page.locator(".add").click();
  let firstKey = "",
    wallet = "";
  await page.route("**/api/v1/wallets", async (route) => {
    if (route.request().method() !== "POST" || firstKey)
      return route.continue();
    firstKey = route.request().headers()["idempotency-key"];
    const result = await route.fetch();
    wallet = (await result.json()).id;
    await route.abort();
  });
  await page.locator("form button").dblclick();
  await expect(page.getByText("نتیجه هنوز مشخص نیست")).toBeVisible();
  await page.reload();
  await page.getByText("بررسی مجدد").waitFor();
  await page.locator("header button").click();
  await page.locator("input[type=email]").fill(email);
  await page.locator("input[type=password]").fill("Synthetic!Test42");
  await page.locator("form button").click();
  await expect(page.getByText("بررسی مجدد")).toBeVisible();
  const replay = page.waitForResponse(
    (r) => r.url().endsWith("/wallets") && r.request().method() === "POST",
  );
  await page.getByText("بررسی مجدد").click();
  const response = await replay;
  expect(response.request().headers()["idempotency-key"]).toBe(firstKey);
  expect(response.headers()["idempotent-replay"]).toBe("true");
  expect((await response.json()).id).toBe(wallet);
});

test("activate MFA and sign in with Persian digits", async ({ page }) => {
  const email = randomUUID() + "@example.invalid",
    password = "Synthetic!Test42";
  const submit = () => page.locator("form button").click();
  const login = async () => {
    await page.locator("input[type=email]").fill(email);
    await page.locator("input[type=password]").fill(password);
    await submit();
  };
  await page.goto("/Register");
  await login();
  await expect(page.getByText("حساب ایجاد شد")).toBeVisible();
  await login();
  await page.locator(".add").waitFor();
  await page.goto("/SetupMfa");
  await page.locator("input[type=password]").fill(password);
  const setup = page.waitForResponse((r) => r.url().endsWith("/mfa/setup"));
  await submit();
  const secret = new URL(
    (await (await setup).json()).otpauthUri,
  ).searchParams.get("secret")!;
  const bits = Array.from(secret.replace(/=+$/, ""), (c) =>
    "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".indexOf(c).toString(2).padStart(5, "0"),
  ).join("");
  const key = Buffer.from(bits.match(/.{8}/g)!.map((s) => parseInt(s, 2)));
  async function verify() {
    const input = page.locator("[autocomplete=one-time-code]");
    await input.waitFor();
    const counter = Buffer.alloc(8);
    counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30000)));
    const hash = createHmac("sha1", key).update(counter).digest();
    const code = (hash.readUInt32BE(hash[19] & 15) & 0x7fffffff) % 1000000;
    await input.fill(
      String(code)
        .padStart(6, "0")
        .replace(/\d/g, (d) => "۰۱۲۳۴۵۶۷۸۹"[Number(d)]),
    );
    await submit();
  }
  await page.locator("section button").first().click();
  await verify();
  await login();
  await expect(page.locator("#otp-help")).toBeVisible();
  await verify();
  await expect(page.locator(".add")).toBeVisible();
  await page.reload();
  await expect(page.locator(".add")).toBeVisible();
});
