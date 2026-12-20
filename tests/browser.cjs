const { chromium } = require("playwright");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const { pathToFileURL } = require("node:url");
const fixture = path.resolve(process.argv[2] || "artifacts/ui");
const uri = (name) => pathToFileURL(path.join(fixture, name)).href;
const chrome = process.env.CHROME_PATH;
(async () => {
  const browser = await chromium.launch({
    executablePath: chrome || undefined,
    headless: true,
    chromiumSandbox: true,
    args: [
      "--disable-extensions",
      "--disable-background-networking",
      "--host-resolver-rules=MAP * ~NOTFOUND"
    ]
  });
  try {
    const ctx = await browser.newContext({
      offline: true,
      serviceWorkers: "block",
      viewport: { width: 1280, height: 830 }
    });
    const page = await ctx.newPage();
    page.setDefaultTimeout(4500);
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    page.on("console", (e) => {
      if (e.type() === "error") errors.push(e.text().slice(0, 155));
    });
    page.on("request", (req) => {
      if (/^https?:/.test(req.url())) errors.push("network");
    });
    const click = (action) =>
      page
        .locator('[data-do="' + action + '"]:visible')
        .first()
        .click();
    const shot = (name) =>
      page.screenshot({ path: path.join(fixture, name + ".png"), animations: "disabled" });
    const fits = async () =>
      assert(
        await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),
        "horizontal overflow"
      );
    await page.goto(uri("studio.html"));
    await fits();
    await shot("home");
    await click("help");
    assert.match(await page.locator("#panel").innerText(), /仅供研究与学习交流/);
    assert.match(await page.locator("#panel").innerText(), /法律责任，均由使用者自行承担/);
    await click("close");
    await click("example");
    await fits();
    await shot("timeline");
    assert.equal(await page.locator(".card").count(), 6);
    await page.locator('[data-filter="alias"]').click();
    assert.equal(await page.locator(".card").count(), 3);
    await page.locator("[data-card]").first().click();
    assert.equal(await page.locator(".trace").count(), 3);
    await shot("detail");
    await page.locator("#panel [data-image]").first().click();
    await page.keyboard.press("Escape");
    await click("close");
    await click("photo");
    await shot("album");
    assert.equal(await page.locator(".tile").count(), 3);
    await page.locator(".tile").first().click();
    await page.keyboard.press("ArrowRight");
    assert.match(await page.locator(".light-top").textContent(), /2 \/ 3/);
    await click("dark-close");
    await click("leave");
    await page.setViewportSize({ width: 780, height: 560 });
    await fits();
    await shot("small");
    await click("example");
    await fits();
    await shot("compact");
    await page.goto(uri("archive.html"));
    await click("help");
    assert.match(await page.locator("#panel").innerText(), /严禁将本工具用于任何非法用途/);
    await click("close");
    await fits();
    assert.equal(await page.locator(".card").count(), 4);
    await page.locator("#search").fill("相机");
    assert.equal(await page.locator(".card").count(), 1);
    await page.locator("#search").fill("");
    await page.locator("#year").selectOption("2014");
    assert.equal(await page.locator(".card").count(), 2);
    assert.equal(await page.locator("img[src=x]").count(), 0);
    await page.setViewportSize({ width: 390, height: 844 });
    for (const action of ["post", "board", "fragment", "activity", "clue", "photo"]) {
      await click(action);
      await fits();
    }
    await click("clue");
    await shot("mobile");
    assert.deepEqual(errors, []);
    console.log("UI OK: welcome, filters, proof, gallery, keyboard, offline, escaping, 3 sizes");
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
