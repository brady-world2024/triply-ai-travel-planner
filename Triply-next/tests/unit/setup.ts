import "@testing-library/jest-dom/vitest";
import React from "react";
import { cleanup } from "@testing-library/react";
import { afterEach, vi } from "vitest";

vi.mock("next/image", () => ({
  default: (rawProps: Record<string, unknown>) => {
    const props = { ...rawProps };
    delete props.fill;
    delete props.priority;
    delete props.unoptimized;
    delete props.blurDataURL;
    delete props.placeholder;
    delete props.loader;
    delete props.quality;
    delete props.sizes;

    const src = props.src;
    const alt = typeof props.alt === "string" ? props.alt : "";
    const srcRecord =
      src && typeof src === "object" ? (src as { src?: string }) : undefined;
    const resolvedSrc = typeof src === "string" ? src : srcRecord?.src ?? "";
    delete props.src;
    delete props.alt;
    return React.createElement("img", { src: resolvedSrc, alt, ...props });
  },
}));

vi.mock("next/link", () => ({
  default: ({
    href,
    children,
    ...props
  }: Record<string, unknown>) => {
    const hrefRecord =
      href && typeof href === "object" ? (href as { pathname?: string }) : undefined;
    const resolvedHref = typeof href === "string" ? href : hrefRecord?.pathname ?? "";
    return React.createElement("a", { href: resolvedHref, ...props }, children as React.ReactNode);
  },
}));

vi.mock("sonner", () => ({
  toast: {
    success: vi.fn(),
    error: vi.fn(),
  },
}));

class ResizeObserverMock {
  observe() {}

  unobserve() {}

  disconnect() {}
}

Object.defineProperty(globalThis, "ResizeObserver", {
  configurable: true,
  writable: true,
  value: ResizeObserverMock,
});

Object.defineProperty(window, "matchMedia", {
  configurable: true,
  writable: true,
  value: vi.fn().mockImplementation((query: string) => ({
    matches: false,
    media: query,
    onchange: null,
    addListener: vi.fn(),
    removeListener: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    dispatchEvent: vi.fn(),
  })),
});

Object.defineProperty(window, "requestAnimationFrame", {
  configurable: true,
  writable: true,
  value: (callback: FrameRequestCallback) => window.setTimeout(() => callback(Date.now()), 0),
});

Object.defineProperty(window, "cancelAnimationFrame", {
  configurable: true,
  writable: true,
  value: (handle: number) => window.clearTimeout(handle),
});

Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
  configurable: true,
  writable: true,
  value: vi.fn(),
});

Object.defineProperty(HTMLInputElement.prototype, "select", {
  configurable: true,
  writable: true,
  value: vi.fn(),
});

afterEach(() => {
  cleanup();
  window.localStorage.clear();
  window.sessionStorage.clear();
});
