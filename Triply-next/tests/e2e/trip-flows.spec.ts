import { expect, test } from "@playwright/test";

import { SAMPLE_SHARE_TOKEN, SAMPLE_TRIP_ID } from "../support/tripFixtures";
import { installAuthApiMock } from "./support/authApiMock";

function addDays(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() + days);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

test.describe("trip flows", () => {
  test("@smoke @pr creates a trip from the home form and opens the owner itinerary page", async ({
    page,
  }) => {
    const auth = await installAuthApiMock(page, {
      startAuthenticated: true,
    });
    await auth.seedSession(page);

    await page.goto("/");

    await page.getByLabel("Destination").fill("Wellington");
    await page.getByLabel("Depart").fill(addDays(5));
    await page.getByLabel("Return").fill(addDays(8));
    await page.getByRole("button", { name: "Create itinerary" }).click();

    await page.waitForURL(`**/trip/${SAMPLE_TRIP_ID}`);

    await expect(page.getByText("Saved owner itinerary")).toBeVisible();
    await expect(page.getByRole("button", { name: "Copy link" })).toBeVisible();
    await expect(
      page.getByRole("button", { name: /Preview images for Cable Car Lookout/i }),
    ).toBeVisible();

    expect(auth.getCallCount("/api/Advisor")).toBe(1);
    expect(auth.getLastCall("/api/Advisor")?.headers["x-csrf-token"]).toBe(
      "playwright-csrf-token",
    );
    expect(auth.getCallCount(`/api/Trips/${SAMPLE_TRIP_ID}`)).toBeGreaterThanOrEqual(1);
  });

  test("@nightly shows the trip creation rate-limit state", async ({ page }) => {
    const auth = await installAuthApiMock(page, {
      startAuthenticated: true,
      advisorFailure: {
        status: 429,
        body: {
          error: "rate_limit_exceeded",
          message:
            "You have reached the trip creation limit. Please wait a moment before creating another trip.",
          retryAfterSeconds: 65,
          traceId: "playwright-rate-limit",
        },
      },
    });
    await auth.seedSession(page);

    await page.goto("/");

    await page.getByLabel("Destination").fill("Seoul");
    await page.getByLabel("Depart").fill(addDays(5));
    await page.getByLabel("Return").fill(addDays(8));
    await page.getByRole("button", { name: "Create itinerary" }).click();

    await expect(
      page.getByText("You have reached the trip creation limit.", { exact: true }).first(),
    ).toBeVisible();
    await expect(page.getByText("Try again in 01:05", { exact: true }).first()).toBeVisible();
    await expect(page.getByRole("button", { name: "Create itinerary" })).toBeDisabled();
  });

  test("@smoke @nightly renders the public shared trip page for anonymous visitors", async ({
    page,
  }) => {
    await installAuthApiMock(page);

    await page.goto(`/share/${SAMPLE_SHARE_TOKEN}`);

    await expect(page.getByText("Shared itinerary")).toBeVisible();
    await expect(
      page.getByText(
        "This is a read-only public share page designed for easy viewing and sharing.",
      ),
    ).toBeVisible();
    await expect(page.getByRole("button", { name: "Logout" })).toHaveCount(0);
  });

  test("@nightly shows a clear error when a share token cannot be found", async ({
    page,
  }) => {
    await installAuthApiMock(page, {
      shareResponses: {
        "missing-token": {
          status: 404,
          body: {
            error: "share_link_not_found",
            message: "Share link not found.",
            traceId: "playwright-share-missing",
          },
        },
      },
    });

    await page.goto("/share/missing-token");

    await expect(page.getByText("This shared trip is not available")).toBeVisible();
    await expect(page.getByText("Share link not found.")).toBeVisible();
  });
});
