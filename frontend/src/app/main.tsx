import React from "react";
import ReactDOM from "react-dom/client";
import App from "./App";
import "../shared/fonts.css";
import "../shared/styles.css";
import { startTheme } from "../shared/theme";
startTheme();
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
