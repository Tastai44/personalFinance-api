# syntax=docker/dockerfile:1
# Two images come out of this file:
#   docker build -t personal-finance-api .                          the API
#   docker build -t personal-finance-migrate --target migrate .     applies database migrations

# --- Build with the full SDK (large, never shipped) ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Packages first: Docker reuses this slow step until the project file changes.
COPY global.json dotnet-tools.json ./
COPY src/PersonalFinance.API/PersonalFinance.API.csproj src/PersonalFinance.API/
RUN dotnet restore src/PersonalFinance.API

COPY src/ src/
RUN dotnet publish src/PersonalFinance.API -c Release --no-restore -o /app

# --- A single program containing all migrations ---
FROM build AS bundle
RUN dotnet tool restore
# EF creates the DbContext to read the model but does not connect, so a placeholder will do.
RUN ConnectionStrings__DefaultConnection="Host=unused" \
    dotnet ef migrations bundle --project src/PersonalFinance.API --configuration Release -o /migrate/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migrate
WORKDIR /migrate
COPY --from=bundle /migrate/efbundle ./
USER $APP_UID
ENTRYPOINT ["./efbundle"]

# --- The API: runtime only, as a non-root user, listening on port 8080 ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "PersonalFinance.API.dll"]
