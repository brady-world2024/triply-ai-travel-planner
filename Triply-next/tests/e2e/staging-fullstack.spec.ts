import { expect, type Locator, test } from "@playwright/test";

const ENABLED = process.env.PLAYWRIGHT_STAGING_FULLSTACK === "true";
const DEFAULT_DESTINATION = "Wellington";

function requiredEnv(name: string): string {
  const value = process.env[name]?.trim();
  if (!value) {
    throw new Error(
      `${name} is required for staging full-stack E2E. Set it before running npm run test:e2e:staging-fullstack.`,
    );
  }
  return value;
}

function futureDate(daysFromNow: number): string {
  const date = new Date();
  date.setDate(date.getDate() + daysFromNow);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

async function numericText(locator: Locator) {
  const raw = await locator.textContent();
  const value = Number(raw?.trim());
  if (!Number.isFinite(value)) {
    throw new Error(`Expected numeric text but received: ${raw ?? "<empty>"}`);
  }
  return value;
}

test.describe("staging full-stack itinerary smoke", () => {
  test.skip(!ENABLED, "Set PLAYWRIGHT_STAGING_FULLSTACK=true to run real staging full-stack E2E.");
  test.setTimeout(180_000);

  test("@staging @fullstack creates a real-provider trip and opens the public share page", async ({
    browser,
    page,
  }) => {
    requiredEnv("PLAYWRIGHT_BASE_URL");
    const email = requiredEnv("PLAYWRIGHT_STAGING_EMAIL");
    const password = requiredEnv("PLAYWRIGHT_STAGING_PASSWORD");
    const destination = process.env.PLAYWRIGHT_STAGING_DESTINATION?.trim() || DEFAULT_DESTINATION;
    const departDate = process.env.PLAYWRIGHT_STAGING_DEPART_DATE?.trim() || futureDate(1);
    const returnDate = process.env.PLAYWRIGHT_STAGING_RETURN_DATE?.trim() || futureDate(2);

    await page.goto("/login?next=%2F");
    await page.getByLabel("Email").fill(email);
    await page.getByLabel("Password").fill(password);
    await page.getByRole("button", { name: "Sign in" }).click();

    await expect(page.getByRole("button", { name: "Logout" })).toBeVisible();

    await page.getByLabel("Destination").fill(destination);
    await page.getByLabel("Depart").fill(departDate);
    await page.getByLabel("Return").fill(returnDate);
    await page.getByRole("button", { name: "Create itinerary" }).click();

    await page.waitForURL(/\/trip\/[0-9a-f-]{36}$/i, { timeout: 150_000 });

    await expect(page.getByTestId("trip-detail-view")).toBeVisible();
    await expect(page.getByText("Owner itinerary")).toBeVisible();
    await expect(page.getByTestId("trip-destination")).toContainText(destination);

    const ownerDayPlans = page.getByTestId("day-plan");
    await expect(ownerDayPlans.first()).toBeVisible();
    expect(await ownerDayPlans.count()).toBeGreaterThanOrEqual(1);

    const ownerScheduleItems = page.getByTestId("schedule-item");
    await expect(ownerScheduleItems.first()).toBeVisible();
    expect(await ownerScheduleItems.count()).toBeGreaterThanOrEqual(1);

    const daysCount = await numericText(page.getByTestId("trip-days-count"));
    const stopsCount = await numericText(page.getByTestId("trip-stops-count"));
    expect(daysCount).toBeGreaterThanOrEqual(1);
    expect(stopsCount).toBeGreaterThanOrEqual(1);

    const shareUrlText = await page.getByTestId("share-url").first().textContent();
    const shareUrlDisplay = shareUrlText?.trim();
    expect(shareUrlDisplay).toBeTruthy();

    const sharePath = new URL(
      shareUrlDisplay!.startsWith("http") ? shareUrlDisplay! : `https://${shareUrlDisplay!}`,
    ).pathname;
    expect(sharePath).toMatch(/^\/share\/[^/]+$/);
    const normalizedShareUrl = new URL(sharePath, page.url()).toString();

    const anonymousContext = await browser.newContext();
    const anonymousPage = await anonymousContext.newPage();
    try {
      await anonymousPage.goto(normalizedShareUrl);

      await expect(anonymousPage.getByTestId("trip-detail-view")).toBeVisible();
      await expect(anonymousPage.getByText("Shared itinerary")).toBeVisible();
      await expect(anonymousPage.getByText("Read-only public trip")).toBeVisible();
      await expect(anonymousPage.getByTestId("trip-destination")).toContainText(destination);
      await expect(anonymousPage.getByTestId("day-plan").first()).toBeVisible();
      await expect(anonymousPage.getByTestId("schedule-item").first()).toBeVisible();
    } finally {
      await anonymousContext.close();
    }
  });
});
