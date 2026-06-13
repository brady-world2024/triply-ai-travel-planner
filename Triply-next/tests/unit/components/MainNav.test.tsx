import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

const push = vi.fn();
const replace = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({
    push,
    replace,
  }),
}));

vi.mock("@/app/lib/authClient", () => ({
  hasSessionHint: vi.fn(),
}));

vi.mock("@/app/lib/authApi", () => ({
  getMeOptional: vi.fn(),
  logout: vi.fn(),
}));

import MainNav from "@/app/components/MainNav";
import { getMeOptional, logout } from "@/app/lib/authApi";
import { hasSessionHint } from "@/app/lib/authClient";

describe("MainNav", () => {
  beforeEach(() => {
    push.mockReset();
    replace.mockReset();
    vi.mocked(hasSessionHint).mockReset();
    vi.mocked(getMeOptional).mockReset();
    vi.mocked(logout).mockReset();
  });

  it("renders a logged-out navigation when there is no session hint", async () => {
    vi.mocked(hasSessionHint).mockReturnValue(false);

    render(<MainNav />);

    expect(await screen.findByRole("link", { name: "Login" })).toBeVisible();
    expect(screen.queryByRole("link", { name: "History" })).not.toBeInTheDocument();
    expect(getMeOptional).not.toHaveBeenCalled();
  });

  it("renders the authenticated navigation when the session can be restored", async () => {
    vi.mocked(hasSessionHint).mockReturnValue(true);
    vi.mocked(getMeOptional).mockResolvedValue({
      userId: "user-1",
      email: "traveler@example.com",
    });

    render(<MainNav />);

    expect(await screen.findByRole("button", { name: "Logout" })).toBeVisible();
    expect(screen.getByRole("link", { name: "History" })).toBeVisible();
    expect(screen.getByText("traveler")).toBeVisible();
  });

  it("logs out and redirects back to login", async () => {
    const user = userEvent.setup();
    vi.mocked(hasSessionHint).mockReturnValue(true);
    vi.mocked(getMeOptional).mockResolvedValue({
      userId: "user-1",
      email: "traveler@example.com",
    });
    vi.mocked(logout).mockResolvedValue(undefined);

    render(<MainNav />);

    await user.click(await screen.findByRole("button", { name: "Logout" }));

    await waitFor(() => {
      expect(logout).toHaveBeenCalledTimes(1);
    });
    expect(replace).toHaveBeenCalledWith("/login");
  });
});
