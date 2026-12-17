FROM node:24-alpine AS web
WORKDIR /web
ENV ASTRO_TELEMETRY_DISABLED=1
COPY clients/web/package*.json ./
RUN npm ci --no-audit --no-fund
COPY clients/web/src/ src/
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS publish
WORKDIR /src
COPY backend/Koinoxtista.csproj backend/
RUN dotnet restore backend/Koinoxtista.csproj
COPY clients/admin/src/content/catalog.json clients/admin/src/content/
COPY backend/ backend/
COPY contracts/ contracts/
COPY modules/ modules/
COPY integrations/ integrations/
COPY --from=web /web/dist/ backend/wwwroot/
RUN dotnet publish backend/Koinoxtista.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=publish /publish/ ./
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R app:app /home/app/.aspnet
USER app
ENTRYPOINT ["dotnet", "Koinoxtista.dll"]
