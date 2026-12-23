# Deployment guide

Works on any host that runs a Docker container.

## 1. Try it locally first

```bash
docker compose up --build
```

This runs the production images against a local throwaway database. http://localhost:8080/health should
say `Healthy`. Swagger is off, as in production. Clean up with `docker compose down --volumes`.

## 2. Settings

Set these as environment variables or secrets on the host. Two underscores mean "inside".

| Variable | Required | Value |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | yes | Supabase **session pooler** (port 5432) with the limited `finance_app` login; see [Database login](#database-login-for-the-api) |
| `Jwt__SigningKey` | yes | A new random secret of 32+ characters. **Not** the one from development |
| `ReverseProxy__ProxyCount` | usually `1` | How many proxies are in front of the app. Leave at `0` only if clients connect directly |
| `AllowedHosts` | recommended | Your domain, e.g. `api.example.com`. If health checks then fail with 400, the host probes by IP address: add that name too, separated by `;` |
| `Cors__AllowedOrigins__0` | with a frontend | The web app's exact origin, e.g. `https://app.example.com`; continue with `__1`, `__2`. Also used to refuse login/refresh/logout calls from other websites |
| `ASPNETCORE_HTTP_PORTS` | if the host asks | Defaults to `8080` |

Generate a signing key in PowerShell:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

Changing the key later makes every current access token invalid. Clients recover by refreshing.

### Database login for the API

The API should not use the `postgres` login, which can change and drop tables. Give it its own, once:

1. Apply the migrations with the `postgres` login (section 4, step 4). The tables must exist first.
2. Generate a password of letters and digits, so that it needs no escaping in a connection string:
   ```powershell
   $b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); -join ($b | ForEach-Object { $_.ToString('x2') })
   ```
3. Paste `deploy/create-app-role.sql` into the Supabase SQL editor, put the password in, and run it. The result should
   be `true, false, false`. Then delete the query from the editor, because it contains the password.
4. Give the API this connection string:
   ```text
   Host=aws-0-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=finance_app.<project-ref>;Password=<that password>;SSL Mode=Require;Maximum Pool Size=10
   ```

`Maximum Pool Size` keeps the API below the pooler's connection limit; check yours in the Supabase database settings.
Never give the API's host the `postgres` password. Only migrations need it, and they run from your computer.

### Web app and API on the same site

**Put the web app and the API on the same site.** The refresh token is a `SameSite=Strict` cookie, so
browsers send it only when both share a registrable domain: `app.example.com` with `api.example.com` works,
`myapp.vercel.app` with `myapi.onrender.com` does not, and users would be logged out on every page load.
Platform subdomains such as `*.vercel.app` and `*.onrender.com` each count as their own site, so use your own domain.

**Check `ProxyCount`:** too low, and all users share one login limit. Too high, and a client can fake its
address and avoid the limit. Most platforms are `1`; a CDN in front adds one.

## 3. Health checks

| Path | Meaning | Use it for |
|---|---|---|
| `/health/live` | The process is running | Liveness: restart the container on failure |
| `/health` | The database is reachable too | Readiness: stop sending traffic on failure |

## 4. Every release, in this order

1. Run the tests: `dotnet test`
2. **Back up the database.** Check what your Supabase plan includes, or use `pg_dump`.
3. Build both images:
   ```bash
   docker build -t personal-finance-api .
   docker build -t personal-finance-migrate --target migrate .
   ```
4. Apply migrations as a separate step, with the `postgres` login. Put the connection string in the
   `ConnectionStrings__DefaultConnection` variable of your terminal first:
   ```bash
   docker run --rm -e ConnectionStrings__DefaultConnection personal-finance-migrate
   ```
   If it fails, stop. The old version keeps running.
5. Deploy the API image and check `/health`.

**Why not migrate when the API starts?** Two instances could migrate at once, a failed migration would take the
API down, and the API would need permission to change tables.

To review the SQL first:
`dotnet ef migrations script --idempotent --project src/PersonalFinance.API -o migration.sql`

### Changes that remove or rename something
During a release, the old API version briefly runs against the new database. So add the new column first,
release code that uses it, and remove the old column in a later release.

### If a release goes wrong
Redeploy the previous API image. Do not run a migration's `Down`: it can delete data. Fix the problem with a new migration.

## 5. Recommended for production

- **Separate Supabase projects** for development and production.
- **Verify the database certificate.** `SSL Mode=Require` encrypts but does not check who answers. Download the
  certificate from the Supabase database settings, make it available to the container, and use
  `SSL Mode=VerifyFull;Root Certificate=/path/to/certificate.crt`.
- **HTTPS** is provided by the hosting platform. The container itself speaks HTTP on port 8080 and must not be exposed directly.

## 6. Logs

Production writes one JSON object per line to standard output, which hosts collect automatically. When a user
reports a `traceId` such as `00-<trace>-<span>-00`, search the logs for the `<trace>` part.
Query strings, headers and bodies are never logged, because they hold personal data and tokens.

Three warnings at startup are expected: two about "DataProtection" keys (used for cookies, which this API does not
have) and "Failed to determine the https port" (the hosting platform handles HTTPS).
