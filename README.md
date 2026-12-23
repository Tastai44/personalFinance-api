# Personal Finance API

[![Tests](https://github.com/Tastai44/personalFinance-api/actions/workflows/tests.yml/badge.svg)](https://github.com/Tastai44/personalFinance-api/actions/workflows/tests.yml)

A REST API for tracking accounts, income, expenses, transfers and budgets, with financial reports. It is the
back-end for the [Personal Finance web app](https://github.com/Tastai44/personalFinance-webapp).

## Table of contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [Project structure](#project-structure)
- [Architecture](#architecture)
- [API reference](#api-reference)
- [Database](#database)
- [Testing](#testing)
- [Deployment](#deployment)

## Features

- **Accounts:** cash, everyday, savings, credit card, investment and other accounts, with calculated balances.
- **Transactions:** income and expenses with filtering, search, sorting and paging.
- **Transfers:** move money between accounts without counting it as income or expense.
- **Categories:** every new user gets a starter set to rename, archive or extend.
- **Budgets:** monthly limits per category, with progress and copying between months.
- **Reports:** monthly and yearly summaries, category spending, trends, balances and budget performance.
- **Security:** JWT access tokens, rotating refresh tokens, login rate limiting and strict separation of users' data.

## Tech stack

| Purpose | Technology |
|---|---|
| Framework | ASP.NET Core on .NET 10 (LTS) |
| Data access | Entity Framework Core 10, Npgsql |
| Database | PostgreSQL 17 in Docker for development, Supabase for production |
| Validation | FluentValidation |
| Authentication | JWT bearer tokens, refresh token in an `HttpOnly` cookie |
| API documentation | OpenAPI, Swagger UI |
| Testing | xUnit, Testcontainers |

## Getting started

### Prerequisites

- .NET SDK 10 (version pinned in `global.json`)
- Docker Desktop, for the local database and the integration tests

### Installation

```bash
git clone https://github.com/Tastai44/personalFinance-api.git
cd personalFinance-api

# Install the pinned dotnet-ef tool
dotnet tool restore

# Set the key that signs access tokens
dotnet user-secrets set "Jwt:SigningKey" "<random string, 32+ characters>" --project src/PersonalFinance.API

# Start the local database and create its tables
docker compose up -d --wait db
dotnet ef database update --project src/PersonalFinance.API

# Start the API
dotnet run --project src/PersonalFinance.API --launch-profile https
```

| Address | What it is |
|---|---|
| https://localhost:7180/swagger | Swagger UI |
| https://localhost:7180/openapi/v1.json | OpenAPI document |
| https://localhost:7180/health | Health check, including the database |

If the browser does not trust the local certificate, run `dotnet dev-certs https --trust` once.

## Configuration

Settings come from `appsettings.json`, then `appsettings.<Environment>.json`, then user secrets (development only),
then environment variables. Later sources win. In environment variables, write `__` instead of `:`.

| Setting | Default | Description |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | Local Docker database in development | PostgreSQL connection string in Npgsql format |
| `Jwt:SigningKey` | none, **required** | Secret of 32+ characters that signs access tokens |
| `Jwt:Issuer` | `PersonalFinance.API` | Issuer written to and required in access tokens |
| `Jwt:Audience` | `PersonalFinance.Client` | Audience written to and required in access tokens |
| `Jwt:AccessTokenMinutes` | `15` | Access token lifetime, 1 to 60 |
| `Jwt:RefreshTokenDays` | `7` | Refresh token lifetime, 1 to 90 |
| `Cors:AllowedOrigins` | `http://localhost:5173` in development, otherwise none | Web app origins that may call the API |
| `RateLimiting:AuthPermitsPerMinute` | `10` | Login-related requests allowed per minute per IP address |
| `ReverseProxy:ProxyCount` | `0` | Number of proxies in front of the API |
| `AllowedHosts` | `*` | Host names the API answers to |

Never commit secrets. Production values are covered in the [deployment guide](docs/DEPLOYMENT.md).

> [!WARNING]
> Do not put a Supabase connection string in the `ConnectionStrings:DefaultConnection` user secret. User secrets
> override `appsettings.Development.json`, so local runs would write to the real database. To remove one:
> `dotnet user-secrets remove "ConnectionStrings:DefaultConnection" --project src/PersonalFinance.API`

## Project structure

```text
.
├── .github/workflows/                   CI: build and tests
├── deploy/                              SQL for a limited production database login
├── docs/                                Deployment guide
├── src/PersonalFinance.API/
│   ├── Controllers/                     HTTP endpoints
│   ├── Data/                            DbContext, table configurations and starter categories
│   ├── Exceptions/                      Errors that map to HTTP status codes
│   ├── Extensions/                      Service registration, security and hosting setup
│   ├── Infrastructure/                  Error handling, validation filter, current user, token cookie
│   ├── Migrations/                      EF Core migrations
│   ├── Models/
│   │   ├── DTOs/                        Request and response bodies
│   │   ├── Entities/                    Database entities
│   │   └── Enums/
│   ├── Services/
│   │   ├── Implementations/             Business rules
│   │   └── Interfaces/
│   ├── Validators/                      FluentValidation rules
│   └── Program.cs                       Startup and request pipeline
├── tests/
│   ├── PersonalFinance.IntegrationTests/  The whole API against a real PostgreSQL
│   └── PersonalFinance.UnitTests/         Calculations and tokens
├── compose.yaml                         Local database, or a production-like run
├── Dockerfile                           API image and migration image
└── requests.http                        Example requests for Visual Studio and VS Code
```

## Architecture

```text
Controllers (HTTP) → Services (business rules) → ApplicationDbContext → PostgreSQL
```

- **No repository layer.** Services use the EF Core `DbContext` directly.
- **Calculated, not stored.** Balances, spending and reports are worked out from the transactions, so they cannot
  drift from them.
- **Transfers are two linked rows,** one per account. They are always written together and never count as income or
  expense.
- **Users are separated twice.** Every query filters by the user id in the token, and composite foreign keys stop a
  row from pointing at another user's account or category.
- **Private by default.** An endpoint needs a valid token unless it is explicitly marked as anonymous.

## API reference

This is a summary. Swagger UI has the full details while the API runs in development. For Postman, import
`https://localhost:7180/openapi/v1.json`.

### Endpoints

| Area | Method | Path |
|---|---|---|
| Auth | `POST` | `/api/auth/register`, `/api/auth/login`, `/api/auth/refresh`, `/api/auth/logout` |
| Profile | `GET`, `PUT` | `/api/users/me` |
| | `PUT` | `/api/users/me/password` |
| Accounts | `GET`, `POST` | `/api/accounts` |
| | `GET`, `PUT`, `DELETE` | `/api/accounts/{id}` |
| | `POST` | `/api/accounts/{id}/archive`, `/api/accounts/{id}/unarchive` |
| | `GET` | `/api/accounts/{id}/balance`, `/api/accounts/{id}/transactions` |
| Categories | `GET`, `POST` | `/api/categories` |
| | `GET`, `PUT`, `DELETE` | `/api/categories/{id}` |
| | `POST` | `/api/categories/{id}/archive`, `/api/categories/{id}/unarchive` |
| Transactions | `GET`, `POST` | `/api/transactions` |
| | `GET`, `PUT`, `DELETE` | `/api/transactions/{id}` |
| Transfers | `POST` | `/api/transfers` |
| | `GET`, `PUT`, `DELETE` | `/api/transfers/{id}` |
| Budgets | `GET`, `POST` | `/api/budgets` |
| | `GET`, `PUT`, `DELETE` | `/api/budgets/{id}` |
| | `POST` | `/api/budgets/copy` |
| Reports | `GET` | `/api/reports/monthly-summary`, `/api/reports/yearly-summary` |
| | `GET` | `/api/reports/category-spending`, `/api/reports/income-vs-expenses`, `/api/reports/trends` |
| | `GET` | `/api/reports/account-balances`, `/api/reports/budget-performance` |
| Health | `GET` | `/health`, `/health/live` |

### Authentication

Every endpoint except those under `/api/auth` and `/health` needs an `Authorization: Bearer <accessToken>` header.

- **Access token:** short-lived, returned in the body by register, login and refresh. A web app should keep it in
  memory only.
- **Refresh token:** never in a body. It is set as an `HttpOnly; Secure; SameSite=Strict` cookie named
  `refresh_token`, limited to `/api/auth`. Refresh and logout take no body; they read this cookie.
- **Renewing:** call `POST /api/auth/refresh` with `credentials: "include"` on page load and after a 401. Each refresh
  token works once. Sending one that was already exchanged ends all of the user's sessions, as it may be stolen.
- **Other websites:** requests to `/api/auth/*` from an origin outside `Cors:AllowedOrigins` get 403.

### Conventions

- Errors are ProblemDetails (RFC 7807) with a `traceId` that also appears in the server log.
- Another user's data returns 404, exactly like data that does not exist.
- 409 means a conflict: a duplicate name, a record still in use, or a simultaneous edit.
- 429 means too many login-related requests.
- Amounts are positive decimals with up to 4 decimal places; the type gives the direction.
- Dates are `yyyy-MM-dd`. Timestamps are UTC.
- Amounts in different currencies are never added together.

## Database

### Local database

`dotnet run` and `dotnet ef` use the Docker database on port 5434, set in `appsettings.Development.json`.

| Task | Command |
|---|---|
| Start | `docker compose up -d --wait db` |
| Stop and keep the data | `docker compose stop db` |
| **Delete all local data** | `docker compose down --volumes` |

After deleting the data, start the database and run `dotnet ef database update` again as shown below.

### Migrations

```bash
dotnet ef migrations add <Name> --project src/PersonalFinance.API --output-dir Migrations
dotnet ef database update --project src/PersonalFinance.API
```

These commands work on the local database. Supabase gets its migrations during a release. Never edit a migration that
has already been applied to a shared database; add a new one instead.

### Supabase

Only deployments need a Supabase connection string. In Supabase, open **Connect → Session pooler** and convert the URI
to Npgsql format:

```text
Host=aws-0-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=<db-password>;SSL Mode=Require
```

This `postgres` login is for migrations. The deployed API should use the limited
[`finance_app` login](docs/DEPLOYMENT.md#database-login-for-the-api).

Use the **session** pooler (port 5432). The transaction pooler (6543) breaks prepared statements, and the direct host is
IPv6-only, which many networks do not support.

All tables live in the `finance` schema. In **Project Settings → Data API**, keep `finance` out of the exposed schemas,
or disable the Data API. This API does its own authentication and must be the only way into the data.

## Testing

```bash
dotnet test                                      # everything; Docker must be running
dotnet test tests/PersonalFinance.UnitTests      # unit tests only; no Docker needed
```

The integration tests start their own empty PostgreSQL container and remove it afterwards. They use neither the local
database nor Supabase. CI runs all tests on every push and pull request.

## Deployment

The API ships as a Docker image, with a second image that applies migrations. To try the production setup locally at
http://localhost:8080/health:

```bash
docker compose up --build
```

See the [deployment guide](docs/DEPLOYMENT.md) for settings, release steps, health checks and logs.
