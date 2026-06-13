import { expect, test } from "@playwright/test";

import { installAuthApiMock } from "./support/authApiMock";

test.describe("authentication flows", () => {
  test("@smoke @pr logs in and redirects to the requested protected page", async ({ page }) => {
    const auth = await installAuthApiMock(page);

    await page.goto("/login?next=%2Ftrips");

    await page.getByLabel("Email").fill("traveler@example.com");
    await page.getByLabel("Password").fill("Abcd1234!");
    await page.getByRole("button", { name: "Sign in" }).click();

    await page.waitForURL("**/trips");

    await expect(
      page.getByRole("heading", { name: "Saved itineraries, ready to revisit." }),
    ).toBeVisible();
    await expect(page.getByRole("button", { name: "Logout" })).toBeVisible();
    await expect(page.getByText("Welcome, traveler")).toBeVisible();

    expect(auth.getCallCount("/api/Auth/login")).toBe(1);
    expect(auth.getLastCall("/api/Auth/login")?.headers["x-csrf-token"]).toBe(
      "playwright-csrf-token",
    );

    await expect
      .poll(() => page.evaluate(() => window.localStorage.getItem("triply_session")))
      .toBe("1");
    await expect
      .poll(() => page.evaluate(() => window.localStorage.getItem("triply_token")))
      .toBe("playwright-login-token");
  });

  test("@smoke @pr logs out, clears client auth state, and returns to login", async ({ page }) => {
    const auth = await installAuthApiMock(page, { startAuthenticated: true });
    await auth.seedSession(page);

    await page.goto("/");

    await expect(page.getByRole("button", { name: "Logout" })).toBeVisible();

    await page.getByRole("button", { name: "Logout" }).click();

    await page.waitForURL("**/login");
    await expect(page.getByRole("button", { name: "Sign in" })).toBeVisible();

    expect(auth.getCallCount("/api/Auth/logout")).toBe(1);
    expect(auth.getLastCall("/api/Auth/logout")?.headers["x-csrf-token"]).toBe(
      "playwright-csrf-token",
    );

    await expect
      .poll(() => page.evaluate(() => window.localStorage.getItem("triply_session")))
      .toBeNull();
    await expect
      .poll(() => page.evaluate(() => window.localStorage.getItem("triply_token")))
      .toBeNull();
  });

  test("@smoke @pr restores the session after a full page reload", async ({ page }) => {
    const auth = await installAuthApiMock(page, { startAuthenticated: true });
    await auth.seedSession(page, "restored-token");

    await page.goto("/");

    await expect(page.getByText("Welcome, traveler")).toBeVisible();
    const meCallsAfterFirstLoad = auth.state.meCount;

    await page.reload();

    await expect(page.getByText("Welcome, traveler")).toBeVisible();
    expect(auth.state.meCount).toBeGreaterThan(meCallsAfterFirstLoad);
    await expect
      .poll(() => page.evaluate(() => window.localStorage.getItem("triply_session")))
      .toBe("1");
  });

  test("@smoke @pr refreshes once after a protected request gets a 401 and then renders the retried data", async ({ page }) => {
    const auth = await installAuthApiMock(page, {
      startAuthenticated: true,
      failTripsOnceUnauthorized: true,
    });
    await auth.seedSession(page, "stale-token");

    await page.goto("/trips");

    await expect(
      page.getByRole("heading", { name: "Saved itineraries, ready to revisit." }),
    ).toBeVisible();
    await expect(page.getByRole("button", { name: "Logout" })).toBeVisible();
    await expect(page.getByText("Wellington").first()).toBeVisible();

    expect(auth.getCallCount("/api/Trips")).toBe(2);
    expect(auth.getCallCount("/api/Auth/refresh")).toBe(1);
    expect(auth.getLastCall("/api/Auth/refresh")?.headers["x-csrf-token"]).toBe(
      "playwright-csrf-token",
    );
  });
});
