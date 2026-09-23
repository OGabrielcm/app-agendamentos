import { defineRailway, project, service } from "railway/iac";

// Last resort for a per-service CaC repo. Prefer one .railway file for the
// project and drop this if you later combine services into that file.
export const partial = "api";

export default defineRailway(() => {
  const api = service("api", {
    healthcheck: "/health/ready",
    healthcheckTimeout: 180,
    preDeploy: "dotnet Agendamentos.Api.dll migrate",
    build: { builder: "DOCKERFILE", dockerfilePath: "Dockerfile" },
    deploy: { restartPolicyType: "ON_FAILURE", restartPolicyMaxRetries: 3 }
  });
  return project("app-agendamentos", {
    resources: [api],
  });
});
