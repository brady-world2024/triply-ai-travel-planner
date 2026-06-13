import { describe, expect, it } from "vitest";

import { loginSchema, registerSchema } from "@/app/validationSchemas/auth";

describe("auth validation schemas", () => {
  it("rejects registration when confirmation does not match", () => {
    const result = registerSchema.safeParse({
      email: "traveler@example.com",
      password: "Abcd1234!",
      confirmPassword: "Abcd1234?",
    });

    expect(result.success).toBe(false);
    if (result.success) return;

    expect(result.error.flatten().fieldErrors.confirmPassword).toContain(
      "Confirm password does not match",
    );
  });

  it("keeps localized login validation messages", () => {
    const result = loginSchema.safeParse({
      email: "",
      password: "",
    });

    expect(result.success).toBe(false);
    if (result.success) return;

    expect(result.error.flatten().fieldErrors.email).toContain("请输入邮箱");
    expect(result.error.flatten().fieldErrors.password).toContain("请输入密码");
  });
});
