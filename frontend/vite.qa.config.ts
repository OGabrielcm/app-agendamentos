import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

const port = Number(process.env.QA_UI_PORT);
if (!Number.isInteger(port) || port < 1 || port > 65535)
  throw new Error("QA_UI_PORT deve indicar uma porta local válida.");

export default defineConfig({
  plugins: [react()],
  envDir: false,
  server: { host: "127.0.0.1", port, strictPort: true },
});
