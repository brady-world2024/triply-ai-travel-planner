import { describe, expect, it } from "vitest";

import { getDateInputMin, tripRequestSchema } from "@/app/validationSchemas/trip";

function addDays(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() + days);
  return getDateInputMin(date);
}

describe("trip validation schema", () => {
  it("formats the minimum date input consistently", () => {
    expect(getDateInputMin(new Date("2030-03-04T10:15:00.000Z"))).toBe("2030-03-04");
  });

  it("rejects return dates earlier than depart dates", () => {
    const result = tripRequestSchema.safeParse({
      destination: "Tokyo",
      departTime: addDays(7),
      returnTime: addDays(6),
      preference: "CompactTravel",
      theme: "LeisureTravel",
      localTravel: "SelfDriving",
    });

    expect(result.success).toBe(false);
    if (result.success) return;

    expect(result.error.flatten().fieldErrors.returnTime).toContain(
      "Return date must be on or after depart date",
    );
  });
});
