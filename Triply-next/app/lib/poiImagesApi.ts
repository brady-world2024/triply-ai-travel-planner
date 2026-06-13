import { http } from "@/app/lib/http";

export type PoiImage = {
  url: string;
  source: "wikimedia" | "stock" | string;
  pageUrl?: string | null;
  license?: string | null;
  author?: string | null;
  attributionText?: string | null;
};

export type PoiImagesResponse = {
  cacheKey: string;
  destination: string;
  name: string;
  canonicalName?: string | null;
  placeType?: string | null;
  category?: string | null;
  images: PoiImage[];
  cachedAt: string;
  expiresAt: string;
};

function asString(v: unknown): string {
  return typeof v === "string" ? v : "";
}

function asNullableString(v: unknown): string | null {
  return typeof v === "string" ? v : null;
}

function toPoiImage(v: unknown): PoiImage | null {
  if (!v || typeof v !== "object") return null;
  const r = v as Record<string, unknown>;
  const url = asString(r.url ?? r.Url);
  if (!url) return null;

  return {
    url,
    source: asString(r.source ?? r.Source) || "stock",
    pageUrl: asNullableString(r.pageUrl ?? r.PageUrl),
    license: asNullableString(r.license ?? r.License),
    author: asNullableString(r.author ?? r.Author),
    attributionText: asNullableString(r.attributionText ?? r.AttributionText),
  };
}

export async function getPoiImages(params: {
  destination: string;
  name: string;
  canonicalName?: string | null;
  placeType?: string | null;
  category?: string | null;
}): Promise<PoiImagesResponse> {
  const resp = await http.get("/api/poi-images", {
    params: {
      destination: params.destination,
      name: params.name,
      canonicalName: params.canonicalName ?? undefined,
      placeType: params.placeType ?? undefined,
      category: params.category ?? undefined,
    },
  });

  const data = (resp.data ?? {}) as Record<string, unknown>;
  const imagesRaw = Array.isArray(data.images) ? data.images : [];
  const images = imagesRaw
    .map(toPoiImage)
    .filter((x): x is PoiImage => x !== null);

  return {
    cacheKey: asString(data.cacheKey ?? data.CacheKey),
    destination: asString(data.destination ?? data.Destination),
    name: asString(data.name ?? data.Name),
    canonicalName: asNullableString(data.canonicalName ?? data.CanonicalName),
    placeType: asNullableString(data.placeType ?? data.PlaceType),
    category: asNullableString(data.category ?? data.Category),
    images,
    cachedAt: asString(data.cachedAt ?? data.CachedAt),
    expiresAt: asString(data.expiresAt ?? data.ExpiresAt),
  };
}
