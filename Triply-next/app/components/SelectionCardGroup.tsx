"use client";

import type { LucideIcon } from "lucide-react";

import { cn } from "@/lib/utils";

export type SelectionCardOption<T extends string> = {
  value: T;
  label: string;
  description: string;
  icon: LucideIcon;
  eyebrow?: string;
};

type SelectionCardGroupProps<T extends string> = {
  legend: string;
  helper?: string;
  value: T;
  onChange: (next: T) => void;
  options: Array<SelectionCardOption<T>>;
  className?: string;
};

export default function SelectionCardGroup<T extends string>({
  legend,
  helper,
  value,
  onChange,
  options,
  className,
}: SelectionCardGroupProps<T>) {
  return (
    <fieldset className="grid gap-4">
      <div className="space-y-1.5">
        <legend className="text-sm font-semibold text-foreground">{legend}</legend>
        {helper ? (
          <p className="text-sm leading-6 text-muted-foreground">{helper}</p>
        ) : null}
      </div>

      <div
        role="radiogroup"
        aria-label={legend}
        className={cn("grid gap-3 sm:grid-cols-2 xl:grid-cols-3", className)}
      >
        {options.map((option) => {
          const Icon = option.icon;
          const selected = option.value === value;

          return (
            <button
              key={option.value}
              type="button"
              role="radio"
              aria-checked={selected}
              onClick={() => onChange(option.value)}
              className={cn(
                "group relative flex h-full rounded-[24px] border px-4 py-4 text-left transition-all duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/70 focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                selected
                  ? "border-primary/65 bg-primary/[0.08] shadow-[0_18px_38px_rgba(170,87,52,0.14)]"
                  : "border-white/70 bg-white/78 shadow-[0_12px_26px_rgba(35,33,28,0.05)] hover:-translate-y-0.5 hover:border-primary/30 hover:bg-white",
              )}
            >
              <div className="flex min-h-full items-start gap-3">
                <div
                  className={cn(
                    "mt-0.5 inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-2xl border transition-colors",
                    selected
                      ? "border-primary/25 bg-primary text-primary-foreground"
                      : "border-border/70 bg-accent/55 text-foreground",
                  )}
                >
                  <Icon className="h-4 w-4" />
                </div>

                <div className="min-w-0 space-y-1.5">
                  {option.eyebrow ? (
                    <p className="text-[11px] font-semibold uppercase tracking-[0.16em] text-muted-foreground">
                      {option.eyebrow}
                    </p>
                  ) : null}
                  <p className="text-sm font-semibold text-foreground">
                    {option.label}
                  </p>
                  <p className="text-sm leading-6 text-muted-foreground">
                    {option.description}
                  </p>
                </div>
              </div>
            </button>
          );
        })}
      </div>
    </fieldset>
  );
}
