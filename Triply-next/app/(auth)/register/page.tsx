"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useMemo } from "react";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";

import { register as registerAccount } from "@/app/lib/authApi";
import {
  getCsrfFailureDetails,
  getErrorMessage,
  getFieldErrors,
} from "@/app/lib/errors";
import {
  PASSWORD_RULES,
  registerSchema,
  type RegisterFormValues,
} from "@/app/validationSchemas/auth";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Button } from "@/components/ui/button";

function getPasswordChecks(password: string) {
  return {
    minLength: password.length >= PASSWORD_RULES.minLength,
    uppercase: /[A-Z]/.test(password),
    lowercase: /[a-z]/.test(password),
    number: /\d/.test(password),
    symbol: /[^A-Za-z0-9]/.test(password),
  };
}

export default function RegisterPage() {
  const router = useRouter();

  const {
    control,
    register,
    handleSubmit,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<RegisterFormValues>({
    resolver: zodResolver(registerSchema),
    mode: "onChange",
    reValidateMode: "onChange",
    defaultValues: {
      email: "",
      password: "",
      confirmPassword: "",
    },
  });

  const passwordValue = useWatch({ control, name: "password" });
  const checks = useMemo(
    () => getPasswordChecks(passwordValue ?? ""),
    [passwordValue],
  );
  const confirmPasswordValue = useWatch({ control, name: "confirmPassword" });

  useEffect(() => {
    // Clear stale server-side mismatch errors once values match again.
    if (
      errors.confirmPassword?.type === "server"
      && (passwordValue ?? "") === (confirmPasswordValue ?? "")
    ) {
      clearErrors("confirmPassword");
    }
  }, [
    clearErrors,
    confirmPasswordValue,
    errors.confirmPassword?.type,
    passwordValue,
  ]);

  const onSubmit = async (values: RegisterFormValues) => {
    try {
      await registerAccount(values);
      toast.success("Registered. Please login.");
      router.push("/login");
    } catch (err: unknown) {
      const fieldErrors = getFieldErrors(err);
      (Object.entries(fieldErrors) as Array<[keyof RegisterFormValues, string]>)
        .forEach(([field, message]) => {
          setError(field, { type: "server", message });
        });

      const csrfFailure = getCsrfFailureDetails(err);
      if (csrfFailure) {
        toast.error("Request validation failed", {
          description: csrfFailure.message,
        });
        return;
      }

      const msg = getErrorMessage(err, "Register failed");
      if (Object.keys(fieldErrors).length === 0) {
        toast.error("Register failed", { description: msg });
      }
    }
  };

  return (
    <div className="mx-auto w-full max-w-md px-4 py-8 sm:py-10">
      <Card>
        <CardHeader>
          <CardTitle>Register</CardTitle>
        </CardHeader>
        <CardContent>
          <form onSubmit={handleSubmit(onSubmit)} className="grid gap-4">
            <div className="grid gap-2">
              <Label htmlFor="register-email">Email</Label>
              <Input
                id="register-email"
                type="email"
                autoComplete="email"
                aria-invalid={errors.email ? "true" : "false"}
                placeholder="you@example.com"
                {...register("email")}
              />
              {errors.email ? (
                <p className="text-sm text-destructive">{errors.email.message}</p>
              ) : null}
            </div>

            <div className="grid gap-2">
              <Label htmlFor="register-password">Password</Label>
              <Input
                id="register-password"
                type="password"
                autoComplete="new-password"
                aria-invalid={errors.password ? "true" : "false"}
                {...register("password")}
              />
              {errors.password ? (
                <p className="text-sm text-destructive">{errors.password.message}</p>
              ) : null}
              <div className="rounded-md border p-3 text-xs text-muted-foreground">
                <div className="font-medium">Password requirements</div>
                <ul className="mt-2 space-y-1">
                  <li className={checks.minLength ? "text-emerald-600" : ""}>
                    [{checks.minLength ? "x" : " "}] At least 8 characters
                  </li>
                  <li className={checks.uppercase ? "text-emerald-600" : ""}>
                    [{checks.uppercase ? "x" : " "}] At least 1 uppercase letter (A-Z)
                  </li>
                  <li className={checks.lowercase ? "text-emerald-600" : ""}>
                    [{checks.lowercase ? "x" : " "}] At least 1 lowercase letter (a-z)
                  </li>
                  <li className={checks.number ? "text-emerald-600" : ""}>
                    [{checks.number ? "x" : " "}] At least 1 number (0-9)
                  </li>
                  <li className={checks.symbol ? "text-emerald-600" : ""}>
                    [{checks.symbol ? "x" : " "}] At least 1 special character
                  </li>
                </ul>
              </div>
            </div>

            <div className="grid gap-2">
              <Label htmlFor="register-confirm-password">Confirm password</Label>
              <Input
                id="register-confirm-password"
                type="password"
                autoComplete="new-password"
                aria-invalid={errors.confirmPassword ? "true" : "false"}
                {...register("confirmPassword")}
              />
              {errors.confirmPassword ? (
                <p className="text-sm text-destructive">
                  {errors.confirmPassword.message}
                </p>
              ) : null}
            </div>

            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? "Creating…" : "Create account"}
            </Button>

            <p className="text-sm text-muted-foreground">
              Already have an account?{" "}
              <Link href="/login" className="underline">
                Login
              </Link>
            </p>
          </form>
        </CardContent>
      </Card>
    </div>
  );
}
