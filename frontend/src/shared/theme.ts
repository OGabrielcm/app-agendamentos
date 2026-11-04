import { useEffect, useState } from "react";

export type Mode = "claro" | "escuro" | "sistema";
export type Visual = "tersk" | "twitter" | "elegant-luxury" | "great-lab";
export const visuals = [
  ["tersk", "tersk"],
  ["twitter", "Twitter"],
  ["elegant-luxury", "Elegant Luxury"],
  ["great-lab", "great lab."],
] as const satisfies readonly (readonly [Visual, string])[];
export const modes = [
  ["claro", "Claro"],
  ["escuro", "Escuro"],
  ["sistema", "Igual ao aparelho"],
] as const satisfies readonly (readonly [Mode, string])[];
const modeKey = "agenda-tema";
const visualKey = "agenda-visual";
const query = "(prefers-color-scheme: dark)";

function read(key: string) {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function write(key: string, value: string) {
  try {
    localStorage.setItem(key, value);
  } catch {}
}

export function storedMode(): Mode {
  const value = read(modeKey);
  return modes.find(([id]) => id === value)?.[0] ?? "sistema";
}

export function storedVisual(): Visual {
  const value = read(visualKey);
  return visuals.find(([id]) => id === value)?.[0] ?? "tersk";
}

export function applyTheme(visual: Visual, mode: Mode) {
  const dark =
    mode === "escuro" ||
    (mode === "sistema" && window.matchMedia(query).matches);
  const root = document.documentElement;
  root.dataset.theme = visual;
  root.dataset.mode = dark ? "dark" : "light";
  document
    .querySelector('meta[name="theme-color"]')
    ?.setAttribute("content", getComputedStyle(root).backgroundColor);
}

export function startTheme() {
  const update = () => applyTheme(storedVisual(), storedMode());
  update();
  window.matchMedia(query).addEventListener("change", update);
}

export function useTheme() {
  const [visual, setVisual] = useState<Visual>(() => storedVisual());
  const [mode, setMode] = useState<Mode>(() => storedMode());
  useEffect(() => applyTheme(visual, mode), [visual, mode]);
  const chooseVisual = (next: Visual) => {
    write(visualKey, next);
    setVisual(next);
  };
  const chooseMode = (next: Mode) => {
    write(modeKey, next);
    setMode(next);
  };
  return { visual, mode, chooseVisual, chooseMode };
}
