// app/lib/authClient.ts
const TOKEN_KEY = "triply_token";
const SESSION_HINT_KEY = "triply_session";
const AUTH_EVENT = "triply:auth";

function notifyAuthChanged() {
  if (typeof window === "undefined") return;
  window.dispatchEvent(new Event(AUTH_EVENT));
}

export function getAccessToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem(TOKEN_KEY);
}

export function clearAccessToken() {
  if (typeof window === "undefined") return;
  localStorage.removeItem(TOKEN_KEY);
}

export function hasSessionHint(): boolean {
  if (typeof window === "undefined") return false;
  return (
    localStorage.getItem(SESSION_HINT_KEY) === "1" ||
    !!localStorage.getItem(TOKEN_KEY)
  );
}

type AuthNotifyOptions = {
  notify?: boolean;
};

export function markLoggedIn(options?: AuthNotifyOptions) {
  if (typeof window === "undefined") return;
  localStorage.setItem(SESSION_HINT_KEY, "1");
  if (options?.notify === false) return;
  notifyAuthChanged();
}

export function setAccessToken(token: string) {
  if (typeof window === "undefined") return;
  localStorage.setItem(TOKEN_KEY, token);
  localStorage.setItem(SESSION_HINT_KEY, "1");
  notifyAuthChanged();
}

export function logoutClient() {
  if (typeof window === "undefined") return;
  clearAccessToken();
  localStorage.removeItem(SESSION_HINT_KEY);
  notifyAuthChanged();
}
