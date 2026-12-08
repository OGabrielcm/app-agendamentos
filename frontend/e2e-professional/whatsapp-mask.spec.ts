import { test, expect } from "@playwright/test";
import { mockApi, respond } from "./mockApi";

test("mascara o WhatsApp do novo cliente e envia só dígitos", async ({
  page,
}) => {
  let sent: unknown = null;
  await mockApi(page, (route, url) =>
    url.pathname === "/api/v2/particular/clientes" &&
    route.request().method() === "POST"
      ? ((sent = route.request().postDataJSON()),
        respond(route, { id: "c9" }, 201))
      : undefined,
  );
  await page.goto("/#/atuacao");
  await page.getByRole("button", { name: "Novo cliente" }).click();
  const dialog = page.getByRole("dialog");
  const phone = dialog.getByLabel("WhatsApp");
  await expect(phone).toHaveAttribute("placeholder", "(00) 00000-0000");

  await phone.pressSequentially("11a98765");
  await expect(phone).toHaveValue("(11) 9876-5");
  await dialog.getByLabel("Nome").fill("Bia Lima");
  await dialog.getByLabel("E-mail").fill("bia@synthetic.invalid");
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();
  await expect(
    dialog.getByText("Informe um número de WhatsApp válido"),
  ).toBeVisible();

  await phone.fill("+55 (21) 3456-7890");
  await expect(phone).toHaveValue("(21) 3456-7890");
  await phone.fill("21987654321999");
  await expect(phone).toHaveValue("(21) 98765-4321");
  await dialog.getByRole("button", { name: "Salvar cliente" }).click();
  await expect(page.getByText("Cliente cadastrado.")).toBeVisible();
  expect(sent).toMatchObject({ mobile: "21987654321" });
});

test("mascara o WhatsApp do perfil e mostra o erro no campo", async ({
  page,
}) => {
  await mockApi(page);
  await page.goto("/#/conta");
  const phone = page.getByLabel("WhatsApp");
  await expect(phone).toHaveValue("(85) 99999-1234");
  await expect(phone).toHaveAttribute("placeholder", "(00) 00000-0000");
  await phone.fill("8533");
  await expect(phone).toHaveValue("(85) 33");
  await page.getByRole("button", { name: "Salvar perfil" }).click();
  await expect(
    page.getByText("Informe um número de WhatsApp válido"),
  ).toBeVisible();
  await phone.fill("8533221100");
  await page.getByRole("button", { name: "Salvar perfil" }).click();
  await expect(page.getByRole("dialog")).toContainText("(85) 3322-1100");
});

test("abre o WhatsApp do cliente sem repetir o código do país", async ({
  page,
}) => {
  await mockApi(page, (route, url) =>
    url.pathname === "/api/v2/particular/clientes" &&
    route.request().method() === "GET"
      ? respond(route, [
          {
            id: "c1",
            name: "Ana Costa",
            email: "ana@synthetic.invalid",
            mobile: "+55 85 99999-0000",
            active: true,
          },
          {
            id: "c2",
            name: "Rui Melo",
            email: "rui@synthetic.invalid",
            mobile: "(21) 3456-7890",
            active: true,
          },
        ])
      : undefined,
  );
  await page.goto("/#/atuacao");
  const ana = page.getByRole("link", {
    name: "Abrir conversa no WhatsApp com Ana Costa",
  });
  await expect(ana).toHaveAttribute("href", "https://wa.me/5585999990000");
  await expect(ana).toHaveText("(85) 99999-0000");
  await expect(
    page.getByRole("link", {
      name: "Abrir conversa no WhatsApp com Rui Melo",
    }),
  ).toHaveAttribute("href", "https://wa.me/552134567890");
});
