// app/lib/requireAuth.ts
import { logoutClient } from "@/app/lib/authClient";

export function buildLoginUrl(nextPath: string): string {
  const next = encodeURIComponent(nextPath || "/");
  return `/login?next=${next}`;
}

export function currentPathWithSearch(): string {
  if (typeof window === "undefined") return "/";
  return `${window.location.pathname}${window.location.search}`;
}

export function redirectToLogin(nextPath = currentPathWithSearch()) {
  if (typeof window === "undefined") return;
  window.location.replace(buildLoginUrl(nextPath));
}

export function handleUnauthorized(nextPath = currentPathWithSearch()) {
  logoutClient();
  redirectToLogin(nextPath);
}
