# Personal Finance Management API

A REST API for tracking accounts, income, expenses, transfers and budgets, with financial reports.
Built with ASP.NET Core (.NET 10 LTS), EF Core and Supabase PostgreSQL.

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

## Deployment

See [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md). To run the production setup locally: `docker compose up --build`.

## API overview

Every endpoint except register, login, refresh and logout needs an `Authorization: Bearer <accessToken>` header.

| Area | Endpoints |
|---|---|
| Auth | `POST /api/auth/register`, `/login`, `/refresh`, `/logout` |
| Profile | `GET, PUT /api/users/me` · `PUT /api/users/me/password` |
| Accounts | `GET, POST /api/accounts` · `GET, PUT, DELETE /api/accounts/{id}` · `POST .../archive`, `.../unarchive` · `GET .../balance`, `.../transactions` |
| Categories | `GET, POST /api/categories` · `GET, PUT, DELETE /api/categories/{id}` · `POST .../archive`, `.../unarchive` |
| Transactions | `GET, POST /api/transactions` · `GET, PUT, DELETE /api/transactions/{id}` |
| Transfers | `POST /api/transfers` · `GET, PUT, DELETE /api/transfers/{id}` |
| Budgets | `GET, POST /api/budgets` · `GET, PUT, DELETE /api/budgets/{id}` · `POST /api/budgets/copy` |
| Reports | `GET /api/reports/monthly-summary`, `/category-spending`, `/yearly-summary`, `/income-vs-expenses`, `/trends`, `/account-balances`, `/budget-performance` |

Full details are in Swagger UI. For Postman, import `https://localhost:7180/openapi/v1.json` while the
API runs. `requests.http` holds a walkthrough for Visual Studio or the VS Code REST Client extension.

### Conventions
- Errors are ProblemDetails (RFC 7807) with a `traceId` that also appears in the server log.
- Someone else's data returns 404, exactly like data that does not exist.
- 409 means a conflict: a duplicate name, a record still in use, or a simultaneous edit.
- Amounts are positive decimals with up to 4 decimal places; the type gives the direction.
- Dates are `yyyy-MM-dd`. Timestamps are UTC.
- Amounts in different currencies are never added together.

## Design in brief
- **Layers:** controllers (HTTP) → services (business rules) → `ApplicationDbContext`. No repository layer.
- **Balances, spending and reports are calculated, never stored**, so they cannot drift from the transactions.
- **A transfer is two linked rows**, one per account, always written together and never counted as income or expense.
- **User isolation is enforced twice:** every query filters by the user id in the token, and composite
  foreign keys stop a row from pointing at another user's account or category.
