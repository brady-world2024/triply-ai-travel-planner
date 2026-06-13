"use client";

import Link from "next/link";
import { Suspense } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";

import { login } from "@/app/lib/authApi";
import {
  getCsrfFailureDetails,
  getErrorMessage,
  getErrorStatus,
  getFieldErrors,
} from "@/app/lib/errors";
import { loginSchema, type LoginFormValues } from "@/app/validationSchemas/auth";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Button } from "@/components/ui/button";

function LoginCardSkeleton() {
  return (
    <div className="mx-auto w-full max-w-md px-4 py-8 sm:py-10">
      <Card>
        <CardHeader>
          <CardTitle>Login</CardTitle>
        </CardHeader>
        <CardContent>
          <div className="grid gap-4">
            <div className="grid gap-2">
              <Label htmlFor="login-email-skeleton">Email</Label>
              <Input id="login-email-skeleton" type="email" disabled />
            </div>
            <div className="grid gap-2">
              <Label htmlFor="login-password-skeleton">Password</Label>
              <Input id="login-password-skeleton" type="password" disabled />
            </div>
            <Button disabled>Sign in</Button>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}

function LoginPageContent() {
  const router = useRouter();
  const searchParams = useSearchParams();

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    mode: "onSubmit",
    reValidateMode: "onChange",
    defaultValues: {
      email: "",
      password: "",
    },
  });

  const onSubmit = async (values: LoginFormValues) => {
    try {
      await login(values.email.trim(), values.password);
      toast.success("Logged in");
      const next = searchParams.get("next");
      router.replace(next && next.startsWith("/") ? next : "/");
    } catch (err: unknown) {
      const fieldErrors = getFieldErrors(err);
      (Object.entries(fieldErrors) as Array<[keyof LoginFormValues, string]>)
        .forEach(([field, message]) => {
          setError(field, { type: "server", message });
        });

      if (Object.keys(fieldErrors).length > 0) return;

      if (getErrorStatus(err) === 401) {
        setError("email", { type: "server", message: "邮箱或密码不正确" });
        setError("password", { type: "server", message: "邮箱或密码不正确" });
        return;
      }

      const csrfFailure = getCsrfFailureDetails(err);
      if (csrfFailure) {
        toast.error("Request validation failed", {
          description: csrfFailure.message,
        });
        return;
      }

      const msg = getErrorMessage(err, "登录失败，请稍后重试");
      toast.error("登录失败", { description: msg });
    }
  };

  return (
    <div className="mx-auto w-full max-w-md px-4 py-8 sm:py-10">
      <Card>
        <CardHeader>
          <CardTitle>Login</CardTitle>
        </CardHeader>
        <CardContent>
          <form onSubmit={handleSubmit(onSubmit)} className="grid gap-4" noValidate>
            <div className="grid gap-2">
              <Label htmlFor="login-email">Email</Label>
              <Input
                id="login-email"
                type="email"
                autoComplete="email"
                aria-invalid={errors.email ? "true" : "false"}
                className={errors.email ? "border-destructive focus-visible:ring-destructive" : ""}
                {...register("email")}
              />
              {errors.email ? (
                <p className="text-sm leading-5 text-destructive">{errors.email.message}</p>
              ) : null}
            </div>

            <div className="grid gap-2">
              <Label htmlFor="login-password">Password</Label>
              <Input
                id="login-password"
                type="password"
                autoComplete="current-password"
                aria-invalid={errors.password ? "true" : "false"}
                className={errors.password ? "border-destructive focus-visible:ring-destructive" : ""}
                {...register("password")}
              />
              {errors.password ? (
                <p className="text-sm leading-5 text-destructive">{errors.password.message}</p>
              ) : null}
            </div>

            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? "Signing in..." : "Sign in"}
            </Button>

            <p className="text-sm text-muted-foreground">
              No account?{" "}
              <Link href="/register" className="underline">
                Register
              </Link>
            </p>
          </form>
        </CardContent>
      </Card>
    </div>
  );
}

export default function LoginPage() {
  return (
    <Suspense fallback={<LoginCardSkeleton />}>
      <LoginPageContent />
    </Suspense>
  );
}
