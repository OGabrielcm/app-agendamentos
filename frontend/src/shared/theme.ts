import { useEffect, useState } from "react";

export type Theme = "claro" | "escuro" | "sistema";
const key = "agenda-tema";
const query = "(prefers-color-scheme: dark)";

export function storedTheme(): Theme {
  try {
    const value = localStorage.getItem(key);
    return value === "escuro" || value === "sistema" ? value : "claro";
  } catch {
    return "claro";
  }
}

export function applyTheme(theme: Theme) {
  const dark =
    theme === "escuro" ||
    (theme === "sistema" && window.matchMedia(query).matches);
  document.documentElement.dataset.theme = dark ? "dark" : "light";
  document
    .querySelector('meta[name="theme-color"]')
    ?.setAttribute("content", dark ? "#0f1714" : "#173d35");
}

export function useTheme() {
  const [theme, setTheme] = useState<Theme>(() => storedTheme());
  useEffect(() => {
    applyTheme(theme);
    if (theme !== "sistema") return;
    const media = window.matchMedia(query);
    const update = () => applyTheme(theme);
    media.addEventListener("change", update);
    return () => media.removeEventListener("change", update);
  }, [theme]);
  const choose = (next: Theme) => {
    try {
      localStorage.setItem(key, next);
    } catch {}
    setTheme(next);
  };
  return [theme, choose] as const;
}
