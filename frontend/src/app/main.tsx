import React from "react";
import ReactDOM from "react-dom/client";
import "@fontsource-variable/manrope";
import "@fontsource/dm-serif-display/400.css";
import App from "./App";
import "../shared/styles.css";
import { applyTheme, storedTheme } from "../shared/theme";
applyTheme(storedTheme());
ReactDOM.createRoot(document.getElementById("root")!).render(
  <React.StrictMode>
    {import.meta.env.VITE_SYNTHETIC_STAGING === "true" && (
      <div className="synthetic-staging-banner" role="note">
        AMBIENTE DE TESTE — dados fictícios
      </div>
    )}
    <App />
  </React.StrictMode>,
);
