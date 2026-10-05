import { test, expect } from "@playwright/test";
import { readFileSync } from "node:fs";
import { authenticateQaActor, openQaSession } from "./qa-session";

const manifestPath = process.env.QA_ENV_FILE;
if (!manifestPath)
  throw new Error("A jornada exige manifesto de QA sintético.");
const env = JSON.parse(readFileSync(manifestPath, "utf8")) as {
  uiUrl: string;
  apiUrl: string;
  container: string;
  agendaAiEnabled: boolean;
  seedDate: string;
  companyId: string;
  professionalId: string;
  accounts: { staff: { email: string; password: string } };
};

type Booking = {
  id: string;
  customerId: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  startTime: string;
  endTime: string;
  status: string;
  seriesId: string;
  seriesIndex: number;
};

for (const width of [1440, 390]) {
  for (const company of [false, true]) {
    test(`quantidade inteira cria série ${company ? "empresarial" : "particular"} em ${width}px`, async ({
      page,
      request,
    }, testInfo) => {
      await page.setViewportSize({ width, height: 1000 });
      const session = await authenticateQaActor(env);
      const headers = {
        Authorization: `Bearer ${session.accessToken}`,
        "X-Agenda-Request": "1",
      };
      const context = company
        ? `/api/v2/empresas/${env.companyId}`
        : "/api/v2/particular";
      const run = `${Date.now().toString(36)}-${width}-${company}`;
      const customerName = `Cliente sintético quantidade ${run}`;
      const serviceName = `Consulta sintética quantidade ${run}`;
      const customerResponse = await request.post(
        `${env.apiUrl}${context}/clientes`,
        {
          headers,
          data: {
            name: customerName,
            email: `quantidade-${run}@example.test`,
            mobile: `859${String(Date.now()).slice(-8)}`,
          },
        },
      );
      expect(customerResponse.status()).toBe(201);
      const customer = (await customerResponse.json()) as { id: string };
      const serviceResponse = await request.post(
        `${env.apiUrl}${context}/servicos`,
        {
          headers,
          data: { name: serviceName, durationMinutes: 30, price: 55 },
        },
      );
      expect(serviceResponse.status()).toBe(201);
      const service = (await serviceResponse.json()) as { id: string };
      const offset = width === 1440 ? 70 : 140;
      const dates = [0, 7, 14].map((days) =>
        new Date(
          Date.parse(`${env.seedDate}T12:00:00Z`) + (offset + days) * 86400000,
        )
          .toISOString()
          .slice(0, 10),
      );
      const base = `${context}/agendamentos`;
      const existingResponse = await request.get(
        `${env.apiUrl}${base}?from=${dates[0]}&to=${dates.at(-1)}`,
        { headers },
      );
      expect(existingResponse.status()).toBe(200);
      const existing = (await existingResponse.json()) as Booking[];
      const firstHour = company ? 9 : 19;
      const startTime = Array.from({ length: company ? 16 : 8 }, (_, index) => {
        const minutes = firstHour * 60 + index * 30;
        return `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
      }).find((candidate) => {
        const end = new Date(`2000-01-01T${candidate}:00Z`);
        end.setUTCMinutes(end.getUTCMinutes() + 30);
        const endsAt = end.toISOString().slice(11, 16);
        return !existing.some(
          (booking) =>
            booking.status === "Agendado" &&
            dates.includes(booking.date) &&
            candidate < booking.endTime.slice(0, 5) &&
            endsAt > booking.startTime.slice(0, 5),
        );
      });
      expect(startTime).toBeDefined();
      if (!startTime)
        throw new Error("O fixture de QA precisa de três horários livres.");
      await openQaSession(page, env, "/agenda");
      await page
        .getByRole("combobox", { name: "Agenda", exact: true })
        .selectOption(company ? env.companyId : "mine");
      await page
        .getByLabel("Data de referência", { exact: true })
        .fill(dates[0]);
      await page.getByRole("button", { name: "Dia", exact: true }).click();
      const editor = page
        .getByRole("heading", {
          name: company ? /^Novo atendimento ·/ : "Novo atendimento particular",
          level: 2,
        })
        .locator("..");
      await expect(editor).toBeVisible();
      if (company) {
        await editor
          .getByLabel("Data do atendimento na empresa", { exact: true })
          .fill(dates[0]);
        await editor
          .getByRole("combobox", { name: "Profissional", exact: true })
          .selectOption(env.professionalId);
        await editor
          .getByRole("combobox", {
            name: "Cadeira ou sala e período acordado",
            exact: true,
          })
          .selectOption("0");
      } else {
        await editor
          .getByLabel("Data do atendimento", { exact: true })
          .fill(dates[0]);
      }
      await editor
        .getByRole("combobox", {
          name: company ? "Cliente da empresa" : "Cliente",
          exact: true,
        })
        .selectOption(customer.id);
      await editor
        .getByRole("combobox", {
          name: company ? "Serviço da empresa" : "Serviço",
          exact: true,
        })
        .selectOption(service.id);
      await editor
        .getByLabel(company ? "Hora de início na empresa" : "Hora de início", {
          exact: true,
        })
        .fill(startTime);
      await editor
        .getByRole("checkbox", {
          name: company
            ? "Repetir este atendimento na empresa"
            : "Repetir este atendimento",
          exact: true,
        })
        .check();
      const count = editor.getByLabel("Quantidade de atendimentos", {
        exact: true,
      });
      const build = editor.getByRole("button", {
        name: "Montar datas",
        exact: true,
      });
      const seriesPosts: string[] = [];
      page.on("request", (event) => {
        if (
          event.method() === "POST" &&
          new URL(event.url()).pathname.startsWith(`${base}/serie`)
        )
          seriesPosts.push(new URL(event.url()).pathname);
      });
      for (const invalid of [
        "2.5",
        "119.5",
        "2.0000000000000001",
        "120.00000000000000001",
        "119.99999999999999999",
        "20000000000000001e-16",
        "",
        "1",
        "121",
      ]) {
        await count.fill(invalid);
        await expect(build).toBeDisabled();
        await expect(editor.locator(".series-preview-row")).toHaveCount(0);
      }
      expect(seriesPosts).toEqual([]);
      await count.fill("3");
      await expect(build).toBeEnabled();
      await build.click();
      await expect(editor.locator(".series-preview-row")).toHaveCount(3);
      expect(
        await editor
          .locator(".series-preview-row input[type=date]")
          .evaluateAll((items) =>
            items.map((item) => (item as HTMLInputElement).value),
          ),
      ).toEqual(dates);
      const previewEvent = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname === `${base}/serie/previa` &&
          response.request().method() === "POST",
      );
      await editor
        .getByRole("button", { name: "Conferir todas as datas", exact: true })
        .click();
      const previewResponse = await previewEvent;
      expect(previewResponse.status()).toBe(200);
      const preview = (await previewResponse.json()) as {
        canCreate: boolean;
        occurrences: unknown[];
      };
      expect(preview.canCreate).toBe(true);
      expect(preview.occurrences).toHaveLength(3);
      await page.screenshot({
        path: testInfo.outputPath("series-integer-preview.png"),
        fullPage: true,
        animations: "disabled",
      });
      const createEvent = page.waitForResponse(
        (response) =>
          new URL(response.url()).pathname === `${base}/serie` &&
          response.request().method() === "POST",
      );
      await editor
        .getByRole("button", { name: "Confirmar 3 atendimentos", exact: true })
        .click();
      const createResponse = await createEvent;
      expect(createResponse.status()).toBe(201);
      const created = (await createResponse.json()) as {
        seriesId: string;
        bookings: Booking[];
      };
      expect(created.bookings).toHaveLength(3);
      expect(new Set(created.bookings.map((booking) => booking.id)).size).toBe(
        3,
      );
      expect(created.bookings.map((booking) => booking.date)).toEqual(dates);
      for (const [index, booking] of created.bookings.entries()) {
        const response = await request.get(
          `${env.apiUrl}${base}/${booking.id}`,
          { headers },
        );
        expect(response.status()).toBe(200);
        expect(await response.json()).toMatchObject({
          id: booking.id,
          customerId: customer.id,
          serviceId: service.id,
          serviceName,
          durationMinutes: 30,
          price: 55,
          date: dates[index],
          startTime,
          status: "Agendado",
          seriesId: created.seriesId,
          seriesIndex: index + 1,
        });
      }
      expect(seriesPosts).toEqual([`${base}/serie/previa`, `${base}/serie`]);
      await expect(
        editor.getByText(
          company
            ? "3 atendimentos criados na empresa."
            : "3 atendimentos criados na sua agenda particular.",
          { exact: true },
        ),
      ).toBeVisible();
      await page.screenshot({
        path: testInfo.outputPath("series-integer-created.png"),
        fullPage: true,
        animations: "disabled",
      });
      expect(
        await page.evaluate(
          () => document.documentElement.scrollWidth <= window.innerWidth,
        ),
      ).toBe(true);
    });
  }
}
