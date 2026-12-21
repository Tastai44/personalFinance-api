# Personal Finance Management API

ASP.NET Core (.NET 10 LTS) REST API with EF Core and Supabase PostgreSQL.

## Prerequisites
- .NET SDK 10 (pinned in `global.json`)
- Docker Desktop (integration tests start a throwaway Postgres container)

## First-time setup

```bash
dotnet tool restore                      # installs the pinned dotnet-ef CLI
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<supabase session-pooler connection string>" --project src/PersonalFinance.API
dotnet user-secrets set "Jwt:SigningKey" "<random string, 32+ characters>" --project src/PersonalFinance.API
dotnet ef database update --project src/PersonalFinance.API
dotnet run --project src/PersonalFinance.API --launch-profile https
```

Swagger UI: https://localhost:7180/swagger · Health: https://localhost:7180/health

### Supabase connection string
In Supabase, open **Connect → Session pooler** and convert the URI to Npgsql format:

```
Host=aws-0-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=<db-password>;SSL Mode=Require
```

Use the **session** pooler (port 5432), not the transaction pooler (6543), which breaks
prepared statements, and not the direct host, which is IPv6-only on many networks.

### Supabase security
All tables live in the `finance` schema. In **Project Settings → Data API**, keep `finance`
out of the exposed schemas (or disable the Data API entirely). This API does its own
authentication and must be the only way into the data.

## Tests

```bash
dotnet test
```

## Migrations

```bash
dotnet ef migrations add <Name> --project src/PersonalFinance.API --output-dir Migrations
dotnet ef database update --project src/PersonalFinance.API
```

Never edit a migration that has already been applied to a shared database. Add a new one instead.
