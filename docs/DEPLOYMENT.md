# Ralphy — Deployment & Operations

## Production topology

| Piece | Where | Notes |
|---|---|---|
| Domain + DNS | **Cloudflare Registrar** | `ralphalcaide.com`. DNS records point at Railway / Cloudflare Pages. See [DOMAIN_HOSTING_STUDY.md](DOMAIN_HOSTING_STUDY.md). |
| Ralphy API | **Railway** ([project](https://railway.com/project/58762467-92f4-4a74-bb35-eb3904391b1c)) | `Ralphy/Ralphy.Api/Dockerfile`; public URL `https://api.ralphalcaide.com` (Railway URL `https://ralph-portfolio-production.up.railway.app` still answers) |
| Ralphy Web | **Railway** (same project) | `Ralphy/Ralphy.Web/Dockerfile`, Vite build baked with build-args `VITE_API_URL` + `VITE_SITE_URL`, served by nginx; public URL `https://ralphalcaide.com`. The old `ralphy-production.up.railway.app` host 301s to it (`nginx.conf`). |
| PostgreSQL 16 | Railway | Connection string via `ConnectionStrings__Default` |
| Media | Cloudinary | Account credentials via env |
| php-currency-converter-app | **Cloudflare Pages** → `https://tools.ralphalcaide.com` (previously [Netlify](https://app.netlify.com/projects/zippy-mousse-7dfbd1/overview)) | Separate repo/frontend; calls `POST /api/shopping-list/parse` with `X-Api-Key` and the Work API. Its origin must be present in `Cors:AllowedOrigins`. |

**Migrations are automatic** — the API runs `Database.Migrate()` on startup (5 retries). No manual EF step on deploy.

## Environment variables (API)

From `.env.example` / Railway service variables (double-underscore = .NET config section):

| Variable | Purpose |
|---|---|
| `ConnectionStrings__Default` | PostgreSQL connection string |
| `Jwt__SecretKey`, `Jwt__Issuer`, `Jwt__Audience` | Admin + Work JWT signing (tokens are separated by a `user_type` claim, not by key). `Jwt__SecretKey` has no default: the API refuses to start without one of at least 32 characters. Locally, set it in `appsettings.Development.json` (gitignored) or user-secrets. |
| `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` | Media uploads |
| `Cors__AllowedOrigins__0..n` | CORS allowlist (web app origin, Netlify converter origin, localhost dev) |
| `Anthropic__ApiKey` (+ model settings) | Claude shopping-list parsing |
| `ShoppingList__ApiKey` | Shared secret for the external `X-Api-Key` consumer |
| `Serilog__WriteTo__2__Name`, `Serilog__WriteTo__2__Args__serverUrl` | Structured logs to Seq (`Seq`, `http://seq:5341`). Set in `docker-compose.yml` only. Never set them where no Seq server runs: unsent log lines pile up in memory. |

**Web build-time variables**: `VITE_API_URL` (`https://api.ralphalcaide.com/api`). Baked into the bundle at `npm run build` — changing it requires a rebuild. `VITE_SITE_URL` (`https://ralphalcaide.com`) is the canonical public origin for SEO tags; it falls back to `window.location.origin`. Keep it in step with the API's `Seo:SiteUrl`, `public/robots.txt` and the static tags in `index.html`.

## Local development

```bash
cp .env.example .env       # fill values
docker compose up --build  # api :5000, web :3000, db :5432, seq UI :5441
```

Frontend-only iteration: `cd Ralphy/Ralphy.Web && npm install --legacy-peer-deps && npm run dev` (Vite dev server on :3000, proxying nothing — it calls `VITE_API_URL` or `http://localhost:5000/api` directly).

Swagger is available at `/swagger` only when `ASPNETCORE_ENVIRONMENT=Development`.

## CI

`.github/workflows/ci.yml` runs on **every push** (all branches) and PRs to `main` and `release/**`:

- **Backend**: `dotnet restore/build/test` (.NET 10, Release). The tests include `Ralphy.Tests/Contract`, which records every route, access rule and response shape; for an intended API change, run them once with `UPDATE_SNAPSHOTS=1` and commit the changed files.
- **Frontend**: `npm ci --legacy-peer-deps && npm run build` (Node 20) with the production `VITE_API_URL`.

Deployment itself is done by Railway (builds the Dockerfiles from the connected repo).

## Branching

- `main` — production.
- `release/*` — a batch of PRs collected off `main`. Railway deploys `main` only, so nothing here is live until the release branch is merged.
- `feature/v1.x-*` — historical feature branches (about/contact, shopping list, timekeeping).
- `v2.0` — public-site redesign: SEO layer + new UI/UX (this branch).

## Operational notes

- **Logs**: Serilog request logging; Seq at `:5441` locally. On Railway, console logs are visible in the service log view and Seq is not used.
- **Rate limits**: shopping-list parse = 10/hour per instance (in-memory fixed window).
- **Upload limits**: 100 MB request body (videos), 10 MB shopping-list images.
- **nginx (web)**: SPA fallback to `index.html`; static assets cached 1 year immutable; `index.html` never cached. v2.0 adds a same-origin proxy of `/sitemap.xml` → API.
