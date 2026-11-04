import { defineRailway, github, project, service } from "railway/iac";

export const partial = "api-staging";

export default defineRailway((ctx) => {
  if (
    ctx.projectId !== "aaa85d4b-ac94-409f-a4e9-d33d550f1fe9" ||
    ctx.environmentId !== "aaaf302f-0be4-40c0-a56c-47df4449b394"
  ) {
    throw new Error("Synthetic staging configuration requires its isolated project and environment.");
  }

  return project("app-agendamentos-staging", {
    resources: [
      service("api", {
        source: github("OGabrielcm/app-agendamentos", {
          branch: "main",
          checkSuites: false,
        }),
        build: { builder: "DOCKERFILE", dockerfilePath: "Dockerfile" },
        preDeploy: "sh -c 'dotnet Agendamentos.Api.dll validate-staging --confirm-staging-synthetic && dotnet Agendamentos.Api.dll migrate && dotnet Agendamentos.Api.dll seed-staging --confirm-staging-synthetic'",
        healthcheck: "/health/ready",
        healthcheckTimeout: 180,
        deploy: {
          sleepApplication: true,
          restartPolicyType: "ON_FAILURE",
          restartPolicyMaxRetries: 3,
        },
      }),
    ],
  });
});
