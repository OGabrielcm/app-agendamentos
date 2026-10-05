import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

const port = Number(process.env.QA_UI_PORT);
if (!Number.isInteger(port) || port < 1 || port > 65535)
  throw new Error("QA_UI_PORT deve indicar uma porta local válida.");

export default defineConfig({
  plugins: [
    react(),
    {
      name: "local-demo-banner",
      transformIndexHtml(html) {
        if (process.env.QA_DEMO_MODE !== "true") return html;
        return html.replace(
          '<div id="root">',
          '<div data-testid="qa-demo-environment" role="note" style="background:#fff2c6;color:#392a00;padding:10px 16px;text-align:center;font:600 14px/1.4 system-ui">AMBIENTE LOCAL DE TESTE — dados fictícios · IA desligada</div><div id="root">',
        );
      },
    },
  ],
  cacheDir: `node_modules/.vite-qa-${port}`,
  envDir: false,
  server: { host: "127.0.0.1", port, strictPort: true },
});
