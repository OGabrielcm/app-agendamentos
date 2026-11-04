import type { Page, Route } from "@playwright/test";

export type Handler = (route: Route, url: URL) => Promise<unknown> | undefined;

export function respond(route: Route, body: unknown, status = 200) {
  return route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

export const profile = {
  nome: "Conta sintética",
  email: "conta@synthetic.invalid",
  whatsApp: "5585999991234",
  profession: "Esteticista",
};

export const services = [
  {
    id: "s1",
    name: "Design de sobrancelha com henna",
    durationMinutes: 90,
    price: 120,
    active: true,
  },
  { id: "s2", name: "Corte", durationMinutes: 30, price: 50, active: false },
];

const week: Record<number, { startTime: string; endTime: string }[]> = {
  1: [{ startTime: "09:00:00", endTime: "19:00:00" }],
  2: [
    { startTime: "08:00:00", endTime: "12:00:00" },
    { startTime: "13:00:00", endTime: "18:00:00" },
  ],
  6: [{ startTime: "09:00:00", endTime: "13:00:00" }],
};

export const hours = {
  configured: true,
  days: [0, 1, 2, 3, 4, 5, 6].map((dayOfWeek) => ({
    dayOfWeek,
    intervals: week[dayOfWeek] ?? [],
  })),
};

export async function mockApi(page: Page, handler?: Handler) {
  await page.route("**/api/**", async (route) => {
    const url = new URL(route.request().url());
    const handled = handler?.(route, url);
    if (handled) return handled;
    const path = url.pathname;
    if (path === "/api/auth/session")
      return respond(route, {
        accessToken: "synthetic-interface-session",
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        usuario: {
          id: "00000000-0000-0000-0000-000000000001",
          nome: "Conta sintética",
        },
      });
    if (path === "/api/v2/fuso-horario")
      return respond(route, { timeZoneId: "Etc/UTC" });
    if (path === "/api/v2/minha-conta/perfil") return respond(route, profile);
    if (path === "/api/v2/particular/horario-atendimento")
      return respond(route, hours);
    if (path === "/api/v2/particular/direitos")
      return respond(route, {
        state: "Paid",
        paidCycle: null,
        monthlyBookingLimit: null,
      });
    if (path === "/api/v2/particular/servicos") return respond(route, services);
    return respond(route, []);
  });
}
