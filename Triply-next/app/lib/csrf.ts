export type CsrfTokenPayload = {
  requestToken: string;
  headerName: string;
};

const SAFE_METHODS = new Set(["GET", "HEAD", "OPTIONS", "TRACE"]);
const DEFAULT_CSRF_HEADER_NAME = "X-CSRF-TOKEN";

const csrfState: {
  token: CsrfTokenPayload | null;
  inFlight: Promise<CsrfTokenPayload | null> | null;
} = {
  token: null,
  inFlight: null,
};

function isRecord(v: unknown): v is Record<string, unknown> {
  return typeof v === "object" && v !== null;
}

export function shouldAttachCsrf(method?: string | null): boolean {
  const normalized = method?.trim().toUpperCase();
  if (!normalized) return false;
  return !SAFE_METHODS.has(normalized);
}

export function invalidateCsrfToken() {
  csrfState.token = null;
  csrfState.inFlight = null;
}

export function normalizeCsrfTokenPayload(data: unknown): CsrfTokenPayload | null {
  if (!isRecord(data)) return null;

  const requestToken =
    typeof data.requestToken === "string" && data.requestToken.trim()
      ? data.requestToken
      : null;

  if (!requestToken) {
    return null;
  }

  const headerName =
    typeof data.headerName === "string" && data.headerName.trim()
      ? data.headerName
      : DEFAULT_CSRF_HEADER_NAME;

  return {
    requestToken,
    headerName,
  };
}

export async function getOrLoadCsrfToken(
  loader: () => Promise<CsrfTokenPayload | null>,
  force = false,
): Promise<CsrfTokenPayload | null> {
  if (!force && csrfState.token) {
    return csrfState.token;
  }

  if (!force && csrfState.inFlight) {
    return csrfState.inFlight;
  }

  csrfState.inFlight = loader()
    .then((token) => {
      csrfState.token = token;
      return token;
    })
    .finally(() => {
      csrfState.inFlight = null;
    });

  return csrfState.inFlight;
}
