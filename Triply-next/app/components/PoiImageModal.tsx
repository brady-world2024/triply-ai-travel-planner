"use client";

import Image from "next/image";
import { useEffect, useMemo, useState } from "react";
import {
  ChevronLeft,
  ChevronRight,
  ExternalLink,
  Image as ImageIcon,
  MapPinned,
  X,
} from "lucide-react";
import { toast } from "sonner";

import { getErrorMessage } from "@/app/lib/errors";
import { getPoiImages, type PoiImagesResponse } from "@/app/lib/poiImagesApi";
import {
  formatCategoryLabel,
  formatEnumLabel,
  type Category,
  type PlaceType,
} from "@/app/lib/tripSchema";
import { Button } from "@/components/ui/button";

const poiImageSessionCache = new Map<string, PoiImagesResponse>();

function buildClientCacheKey(params: {
  destination: string;
  name: string;
  canonicalName?: string | null;
  placeType?: string | null;
  category?: string | null;
}) {
  const core = `${params.destination}|${params.canonicalName ?? params.name}|${
    params.placeType ?? params.category ?? ""
  }`;
  return core.trim().toLowerCase();
}

export default function PoiImageModal({
  destination,
  name,
  canonicalName,
  placeType,
  category,
  isOpen,
  onClose,
}: {
  destination: string;
  name: string;
  canonicalName: string | null;
  placeType: PlaceType | null;
  category: Category;
  isOpen: boolean;
  onClose: () => void;
}) {
  const [loading, setLoading] = useState(false);
  const [data, setData] = useState<PoiImagesResponse | null>(null);
  const [error, setError] = useState<string>("");
  const [activeIndex, setActiveIndex] = useState(0);

  const cacheKey = useMemo(
    () =>
      buildClientCacheKey({
        destination,
        name,
        canonicalName,
        placeType,
        category,
      }),
    [destination, name, canonicalName, placeType, category],
  );

  useEffect(() => {
    if (!isOpen) return;

    const safeDestination = destination.trim();
    const safeName = name.trim();
    if (!safeDestination || !safeName) {
      setData(null);
      setLoading(false);
      setError("Missing place information.");
      return;
    }

    const cached = poiImageSessionCache.get(cacheKey);
    if (cached) {
      setData(cached);
      setError("");
      setLoading(false);
      return;
    }

    let active = true;
    setLoading(true);
    setError("");
    setData(null);

    (async () => {
      try {
        const resp = await getPoiImages({
          destination: safeDestination,
          name: safeName,
          canonicalName,
          placeType,
          category,
        });
        if (!active) return;
        poiImageSessionCache.set(cacheKey, resp);
        setData(resp);
      } catch (e: unknown) {
        if (!active) return;
        const msg = getErrorMessage(e, "Failed to load POI images");
        setError(msg);
        toast.error("POI image load failed", { description: msg });
      } finally {
        if (active) setLoading(false);
      }
    })();

    return () => {
      active = false;
    };
  }, [cacheKey, category, canonicalName, destination, isOpen, name, placeType]);

  useEffect(() => {
    if (!isOpen) return;
    setActiveIndex(0);
  }, [cacheKey, isOpen]);

  const images = data?.images ?? [];

  useEffect(() => {
    if (activeIndex < images.length) return;
    setActiveIndex(0);
  }, [activeIndex, images.length]);

  useEffect(() => {
    if (!isOpen) return;
    const onKeyDown = (ev: KeyboardEvent) => {
      if (ev.key === "Escape") onClose();
      if (images.length <= 1) return;

      if (ev.key === "ArrowLeft") {
        setActiveIndex((curr) => (curr === 0 ? images.length - 1 : curr - 1));
      }

      if (ev.key === "ArrowRight") {
        setActiveIndex((curr) => (curr + 1) % images.length);
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [images.length, isOpen, onClose]);

  if (!isOpen) return null;

  const activeImage = images[activeIndex] ?? null;
  const showControls = images.length > 1;

  return (
    <div className="fixed inset-0 z-[100] bg-[rgba(18,15,11,0.72)] p-2 backdrop-blur-sm sm:p-4">
      <div className="absolute inset-0" onClick={onClose} aria-hidden="true" />

      <div className="relative z-[101] mx-auto flex h-[calc(100dvh-1rem)] w-full max-w-7xl flex-col overflow-hidden rounded-[30px] border border-white/15 bg-[rgba(248,244,238,0.98)] shadow-[0_30px_90px_rgba(0,0,0,0.35)] sm:h-[92dvh]">
        <div className="flex items-start justify-between gap-4 border-b border-border/70 bg-[linear-gradient(90deg,rgba(170,87,52,0.08),rgba(255,255,255,0.55),rgba(120,157,170,0.12))] px-4 py-4 sm:px-6">
          <div className="min-w-0 space-y-2">
            <div className="flex flex-wrap items-center gap-2 text-xs">
              <span className="rounded-full border border-primary/15 bg-primary/10 px-3 py-1 font-semibold uppercase tracking-[0.16em] text-primary">
                {formatCategoryLabel(category)}
              </span>
              {placeType ? (
                <span className="rounded-full border border-border/70 bg-white/75 px-3 py-1 text-muted-foreground">
                  {formatEnumLabel(placeType)}
                </span>
              ) : null}
            </div>
            <h3 className="font-display truncate text-2xl text-foreground sm:text-3xl">
              {name}
            </h3>
            <p className="flex items-center gap-2 text-sm text-muted-foreground">
              <MapPinned className="h-4 w-4 text-primary" />
              {destination}
            </p>
          </div>
          <Button
            type="button"
            variant="ghost"
            size="icon"
            className="shrink-0 bg-white/60 hover:bg-white"
            onClick={onClose}
            aria-label="Close image preview"
          >
            <X className="h-4 w-4" />
          </Button>
        </div>

        <div className="grid min-h-0 flex-1 lg:grid-cols-[minmax(0,1.55fr)_360px]">
          <div className="flex min-h-0 flex-col border-b border-border/70 lg:border-b-0 lg:border-r lg:border-border/70">
            {loading ? (
              <div className="flex h-full min-h-[340px] items-center justify-center bg-muted/20 p-6 text-sm text-muted-foreground">
                Loading images...
              </div>
            ) : error ? (
              <div className="flex h-full min-h-[340px] items-center justify-center p-6">
                <p className="rounded-[22px] border border-destructive/30 bg-destructive/5 px-4 py-3 text-sm text-destructive">
                  {error}
                </p>
              </div>
            ) : !activeImage ? (
              <div className="flex h-full min-h-[340px] items-center justify-center p-6 text-sm text-muted-foreground">
                No images found for this POI yet.
              </div>
            ) : (
              <>
                <div className="relative min-h-[360px] flex-1 bg-zinc-950">
                  <Image
                    src={activeImage.url}
                    alt={`${name} preview ${activeIndex + 1}`}
                    fill
                    unoptimized
                    sizes="(max-width: 1024px) 100vw, 68vw"
                    className="object-cover"
                  />

                  <div className="pointer-events-none absolute inset-x-0 top-0 bg-gradient-to-b from-black/65 to-transparent px-5 py-4 text-xs text-white">
                    <div className="flex items-center justify-between">
                      <span className="rounded-full bg-white/20 px-3 py-1 backdrop-blur">
                        {activeImage.source}
                      </span>
                      <span>
                        {activeIndex + 1} / {images.length}
                      </span>
                    </div>
                  </div>

                  {showControls ? (
                    <>
                      <button
                        type="button"
                        className="absolute left-4 top-1/2 inline-flex h-11 w-11 -translate-y-1/2 items-center justify-center rounded-full border border-white/35 bg-black/45 text-white transition hover:bg-black/70 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/70"
                        onClick={() =>
                          setActiveIndex((curr) =>
                            curr === 0 ? images.length - 1 : curr - 1,
                          )
                        }
                        aria-label="Previous image"
                      >
                        <ChevronLeft className="h-5 w-5" />
                      </button>
                      <button
                        type="button"
                        className="absolute right-4 top-1/2 inline-flex h-11 w-11 -translate-y-1/2 items-center justify-center rounded-full border border-white/35 bg-black/45 text-white transition hover:bg-black/70 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white/70"
                        onClick={() =>
                          setActiveIndex((curr) => (curr + 1) % images.length)
                        }
                        aria-label="Next image"
                      >
                        <ChevronRight className="h-5 w-5" />
                      </button>
                    </>
                  ) : null}
                </div>

                <div className="border-t border-border/70 bg-[rgba(255,255,255,0.72)] p-3 sm:p-4">
                  <div className="grid grid-cols-4 gap-2 sm:grid-cols-6">
                    {images.map((img, idx) => (
                      <button
                        key={`${img.url}-${idx}`}
                        type="button"
                        onClick={() => setActiveIndex(idx)}
                        className={`relative aspect-[4/3] overflow-hidden rounded-[18px] border transition ${
                          idx === activeIndex
                            ? "border-primary ring-2 ring-primary/30"
                            : "border-border/70 hover:border-primary/40"
                        }`}
                        aria-label={`Show image ${idx + 1}`}
                      >
                        <Image
                          src={img.url}
                          alt={`${name} thumbnail ${idx + 1}`}
                          fill
                          unoptimized
                          sizes="(max-width: 640px) 25vw, 12vw"
                          className="object-cover"
                        />
                      </button>
                    ))}
                  </div>
                </div>
              </>
            )}
          </div>

          <aside className="min-h-0 space-y-4 overflow-y-auto p-4 sm:p-5">
            <div className="triply-subtle-panel p-4">
              <h4 className="text-sm font-semibold text-foreground">Attribution</h4>
              <p className="mt-3 text-sm leading-7 text-muted-foreground">
                {activeImage?.attributionText ?? "Attribution unavailable"}
              </p>
              {activeImage?.pageUrl ? (
                <a
                  href={activeImage.pageUrl}
                  target="_blank"
                  rel="noreferrer"
                  className="mt-4 inline-flex items-center gap-1 text-sm font-medium text-primary underline-offset-2 hover:underline"
                >
                  <ExternalLink className="h-4 w-4" />
                  View source page
                </a>
              ) : null}
            </div>

            <div className="triply-subtle-panel p-4">
              <h4 className="text-sm font-semibold text-foreground">Place details</h4>
              <dl className="mt-3 space-y-3 text-sm">
                <div className="flex items-start justify-between gap-3">
                  <dt className="text-muted-foreground">Canonical name</dt>
                  <dd className="text-right font-medium text-foreground">
                    {canonicalName ?? "N/A"}
                  </dd>
                </div>
                <div className="flex items-start justify-between gap-3">
                  <dt className="text-muted-foreground">Place type</dt>
                  <dd className="text-right font-medium text-foreground">
                    {placeType ? formatEnumLabel(placeType) : "N/A"}
                  </dd>
                </div>
                <div className="flex items-start justify-between gap-3">
                  <dt className="text-muted-foreground">Destination</dt>
                  <dd className="text-right font-medium text-foreground">{destination}</dd>
                </div>
              </dl>
            </div>

            <div className="triply-subtle-panel p-4">
              <h4 className="text-sm font-semibold text-foreground">Gallery</h4>
              <div className="mt-3 space-y-2">
                {images.map((img, idx) => (
                  <button
                    key={`list-${img.url}-${idx}`}
                    type="button"
                    onClick={() => setActiveIndex(idx)}
                    className={`flex w-full items-center justify-between rounded-[18px] border px-3 py-3 text-left text-sm transition ${
                      idx === activeIndex
                        ? "border-primary bg-primary/[0.08]"
                        : "border-border/70 bg-white/70 hover:border-primary/40 hover:bg-white"
                    }`}
                  >
                    <span className="inline-flex items-center gap-2 font-medium text-foreground">
                      <ImageIcon className="h-4 w-4 text-muted-foreground" />
                      Image {idx + 1}
                    </span>
                    <span className="text-xs uppercase tracking-[0.16em] text-muted-foreground">
                      {img.source}
                    </span>
                  </button>
                ))}
              </div>
            </div>
          </aside>
        </div>
      </div>
    </div>
  );
}
