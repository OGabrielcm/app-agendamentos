FROM node:22.23.3-bookworm-slim AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
ARG VITE_SYNTHETIC_STAGING=false
ARG VITE_PROFESSIONAL_MODE=false
RUN VITE_API_BASE_URL= VITE_SYNTHETIC_STAGING=$VITE_SYNTHETIC_STAGING VITE_PROFESSIONAL_MODE=$VITE_PROFESSIONAL_MODE npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.400 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY backend/Agendamentos.Api/Agendamentos.Api.csproj backend/Agendamentos.Api/packages.lock.json backend/Agendamentos.Api/
RUN dotnet restore backend/Agendamentos.Api --locked-mode
COPY backend/Agendamentos.Api/ backend/Agendamentos.Api/
RUN dotnet publish backend/Agendamentos.Api -c Release --no-restore -o /app/publish /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0.11
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=frontend /src/frontend/dist ./wwwroot
USER $APP_UID
EXPOSE 8080
CMD ["dotnet", "Agendamentos.Api.dll"]
