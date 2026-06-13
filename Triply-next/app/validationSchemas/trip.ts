import { z } from "zod";

const DATE_INPUT_REGEX = /^\d{4}-\d{2}-\d{2}$/;

function parseDateInput(raw: string): Date | null {
  if (!DATE_INPUT_REGEX.test(raw)) return null;
  const d = new Date(`${raw}T00:00:00`);
  if (Number.isNaN(d.getTime())) return null;
  return d;
}

function startOfToday(): Date {
  const now = new Date();
  return new Date(now.getFullYear(), now.getMonth(), now.getDate());
}

export function getDateInputMin(date = new Date()): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

export const tripRequestSchema = z
  .object({
    destination: z.string().trim().min(1, "Destination required"),

    departTime: z
      .string()
      .min(1, "Depart date required")
      .refine((d) => parseDateInput(d) !== null, { message: "Invalid depart date" }),

    returnTime: z
      .string()
      .min(1, "Return date required")
      .refine((d) => parseDateInput(d) !== null, { message: "Invalid return date" }),

    preference: z.enum(["CompactTravel", "RelaxedTravel", "HybridTravel"]),

    theme: z.enum([
      "LeisureTravel",
      "CultureTravel",
      "NatureTravel",
      "AdventureTravel",
      "BusinessTravel",
      "ShoppingTravel",
    ]),

    localTravel: z.enum(["SelfDriving", "PublicTransportation", "Taxi"]),
  })
  .superRefine((data, ctx) => {
    const today = startOfToday();
    const departDate = parseDateInput(data.departTime);
    const returnDate = parseDateInput(data.returnTime);

    if (departDate && departDate < today) {
      ctx.addIssue({
        code: z.ZodIssueCode.custom,
        message: "Depart date cannot be earlier than today",
        path: ["departTime"],
      });
    }

    if (returnDate && returnDate < today) {
      ctx.addIssue({
        code: z.ZodIssueCode.custom,
        message: "Return date cannot be earlier than today",
        path: ["returnTime"],
      });
    }

    if (departDate && returnDate && returnDate < departDate) {
      ctx.addIssue({
        code: z.ZodIssueCode.custom,
        message: "Return date must be on or after depart date",
        path: ["returnTime"],
      });
    }
  });

export type TripRequestFormValues = z.infer<typeof tripRequestSchema>;
