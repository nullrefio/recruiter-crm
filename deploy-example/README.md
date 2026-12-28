# Example deployment

A starting point for running Recruiter CRM with Docker Compose. **It has never been built or run.** Copy what you need and adapt it.

## Containers

| Container | Role |
|---|---|
| `postgres` | Database `crm`, not published to the host |
| `migrate` | Applies the migrations, then exits. The API waits for it |
| `api` | REST API on port 8080 inside the network |
| `web` | nginx on port 80: serves the website and proxies `/api/` and `/unsubscribe/` |

## Build and run

The images contain no .NET SDK, so publish on a machine that can reach the package sources in `src/nuget.config`. From the repo root (bash):

```bash
dotnet publish src/Nullref.RecruiterCrm.WebsiteApi -c Release -o deploy-out/api
dotnet publish src/Nullref.RecruiterCrm.DataStorage.Migrations -c Release -o deploy-out/migrations

# Local settings must never ship
rm -f deploy-out/api/appsettings.[Dd]evelopment.json deploy-out/migrations/appsettings.[Dd]evelopment.json

(cd src/Nullref.RecruiterCrm.Website && npm ci && npm run build)
mkdir -p deploy-out/web
cp -r src/Nullref.RecruiterCrm.Website/dist deploy-out/web/
cp deploy-example/nginx.conf deploy-out/web/
cp deploy-example/docker-compose.yml deploy-example/Dockerfile.* deploy-out/
cp deploy-example/.env.example deploy-out/.env
```

Fill in `POSTGRES_PASSWORD`, `Jwt__SigningKey` and `PUBLIC_BASE_URL` in `deploy-out/.env`, then run `docker compose up -d --build` in `deploy-out/` (copy the folder to your server first if it is a different machine).

## First administrator

```bash
docker compose run --rm \
  -e SeedAdmin__Email=you@example.com -e SeedAdmin__Password='<strong password>' \
  -e SeedAdmin__FirstName=First -e SeedAdmin__LastName=Last \
  api seed-first-admin
```

## Before real use

- **Run exactly one `api` container.** Scheduled sends run inside it, and a second copy could send a message twice.
- Leave text and email sending off until you have read [compliance](../documentation/tech-docs/compliance.md).
- Add TLS in front of nginx. Twilio and Amazon SNS only call https addresses.
- If you change the Docker network or add a proxy, update `ForwardedHeaders__KnownProxies__0`.
- Never load the demo data on a server.
- Set up backups. None are included.
