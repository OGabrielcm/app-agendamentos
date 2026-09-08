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
USER $APP_UID
EXPOSE 8080
CMD ["dotnet", "Agendamentos.Api.dll"]
