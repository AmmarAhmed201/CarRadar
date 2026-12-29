# CarRadar

Used-car listings in Egypt, collected on a daily schedule from public marketplaces, with their price history, in a portal with a dashboard, filters and a daily digest. Every listing links back to the original ad.

`.NET 10` `ABP 10.7` `Angular 21` `PostgreSQL` `Hangfire` `Redis` `Playwright` `Docker Compose`

[![CI](https://github.com/AmmarAhmed201/CarRadar/actions/workflows/ci.yml/badge.svg)](https://github.com/AmmarAhmed201/CarRadar/actions/workflows/ci.yml)

![Dashboard with ad counts, new ads per day, price bands and best values](docs/images/dashboard.png)

**Status:** personal project. 301 tests pass (domain rules, site parsers on saved pages, and database tests on SQLite).

<details>
<summary>More screenshots</summary>

![Listings with filters](docs/images/listings.png)

![One ad with its price history](docs/images/price-history.png)

</details>

The screenshots use made-up listings.

## Why it's interesting

- **Messy bilingual data.** Ads mix Arabic and English spellings, units and place names. A normalizer maps them to known makes, models and cities.
- **It never guesses.** An unclear value is stored as empty next to its raw text, and a later run never erases a good value with an empty one.
- **It can tell a removed ad from a failed run.** Only complete runs count an ad as missing, so a blocked or interrupted run never retires listings.
- **It is polite.** It checks robots.txt, sends one request at a time per site with delays, and ends the run on blocks, CAPTCHAs and bot checks.
- **It finds good deals.** It compares asking prices with the median for the same make, model and year, and flags prices that look too good to be true.

## How it works

```mermaid
flowchart LR
  H[Hangfire<br>06:00 Cairo] --> R[ScrapeRunner]
  R --> A[Site adapters]
  A --> P[HTTP client or<br>headless Chromium]
  A --> N[Normalizer]
  N --> D[(PostgreSQL)]
  D --> API[ASP.NET Core API]
  API --> UI[Angular portal<br>Arabic and English]
  D --> G[08:30 digest<br>e-mail and Telegram]
```

| Read this first | Why |
|---|---|
| `src/CarRadar.Domain/Normalization` | Turning free text into trusted values |
| `src/CarRadar.Domain/Scraping/ScrapeRunner.cs` | Run lifecycle, partial runs and blocked sites |
| `src/CarRadar.Domain/Listings/BestValueFinder.cs` | The pricing rule |
| `test/CarRadar.Scraping.Tests` | Parser tests on saved pages |

## Ground rules

These are enforced in code and covered by tests:

- **Nothing is made up.** A value the source does not state, or states in a way that cannot be read with
  certainty (a price range, "450" with no unit, two years in one ad, an ambiguous town), is stored as empty,
  next to the raw text it came from. A later run never erases a value with an empty one.
- **Every listing keeps its original URL**, and the UI opens it in a new tab.
- **Polite crawling.** robots.txt is checked (a site that refuses to serve it is treated as off limits);
  one request at a time per site, 2 to 5 seconds apart with random jitter, or the site's Crawl-delay;
  an honest User-Agent; back-off on 429/5xx; 401/403, a 429 that does not clear, CAPTCHAs and bot checks
  end the run as **Blocked** with the reason. Nothing is ever worked around: no logins, no paywalls, no
  disguised clients.
- **Facebook is never scraped.** Marketplace and group ads are added by hand on *Add by link*
  (source "Manual").
- **Only complete runs retire ads.** An ad is marked Removed after 3 complete runs without it (setting).
  A run cut short by a block, an error or the page limit never counts an ad as missing.

## Sources

| Source | How it is read | State (2026-11-04) |
|---|---|---|
| Biddex | Plain HTTP: result pages, then each ad's schema.org `Car` JSON-LD | Works |
| CarSemsar | Plain HTTP: search pages, then each `/listing/` page's label/value pairs | Works |
| Hatla2ee | Headless Chromium: the card data in each result page's Next.js payload (city and area included) | Works; refuses .NET's HTTP client with 403, serves the browser |
| ContactCars | Headless Chromium: the schema.org `ItemList` in each result page (no location, gearbox or fuel) | Works; same 403 for .NET's HTTP client |
| Dubizzle (OLX) | Headless Chromium | **Blocked**: answers "503 Security check"; every run is logged as Blocked |
| Manual | *Add by link* form | For Facebook and anything else |

Each adapter has an on/off switch in `appsettings.json` (`Scraping:Adapters:{Name}`); one that is not
listed is off. Schedules (cron, Africa/Cairo), page limits and on/off per source are edited on the
**Sources** page, which also has *Run now* and the run log.

## Run it with Docker

Needs Docker with Compose v2.

```bash
cp .env.example .env
```

Edit `.env`: set the three secrets, and put a way to reach you in `SCRAPING_USER_AGENT` (site owners see it).

```bash
docker compose up -d --build
```

| What | Where |
|---|---|
| Portal | http://localhost:4200 (sign in as `admin` / `1q2w3E*` and change the password) |
| API, login pages, Swagger | http://localhost:44301, `/swagger` |
| Background jobs | http://localhost:44301/hangfire (needs *Manage sources*) |
| Health | http://localhost:44301/health-status (JSON), `/health-ui` |

The stack is `postgres`, `redis`, `migrator` (runs migrations and seeding on every `up`, then exits),
`api` (the API, Hangfire and the scrapers, with Chromium) and `web` (Angular on nginx). Data, login keys
and logs live in Docker volumes.

The first build downloads the .NET SDK, Node and Chromium (a few GB). Signing keys are made at build time,
so after a rebuild you sign in again.

**Behind a domain with TLS:** put a reverse proxy in front of both ports, set `WEB_URL` and `API_URL` to the
public `https://` addresses and `REQUIRE_HTTPS=true`, then `docker compose up -d` again (the migrator
updates the sign-in redirect addresses).

**Backups:** `docker compose exec postgres pg_dump -U carradar CarRadar > carradar.sql`

## What happens every day

- **06:00 Cairo:** every enabled source runs (one Hangfire job each). A complete Hatla2ee run is about
  730 pages and takes roughly an hour; the others take minutes.
- **08:30 Cairo:** the digest: new ads and price drops within the budget from the last 24 hours (in the
  default governorates, if set), the best values, and any source that failed. Sent by e-mail (SMTP on
  *Settings, Emailing*) and/or Telegram (bot token and chat id on *Settings, CarRadar*). Nothing is sent on a
  day with nothing new. *Send a test digest now* reports each channel's result.

**Best value** means at least 15% (setting) under the median asking price of the same make, model and
year across all sources, with at least 5 priced ads to compare. More than 50% under is flagged "Check":
usually a typo, a down payment or a damaged car.

## Settings

*Administration, Settings, CarRadar*: budget (default 500,000 EGP), default governorates (codes like
`CAI,GIZ`), digest on/off and address, Telegram bot token (stored encrypted, never shown again) and chat
id, missed runs before an ad is removed, best-value threshold.

## Permissions

| Permission | Gives |
|---|---|
| `CarRadar.Listings` | Listings, ad pages, favorites, notes |
| `CarRadar.Listings.CreateManual` | *Add by link* |
| `CarRadar.Dashboard` | The dashboard |
| `CarRadar.Sources.Manage` | Sources, run log, *Run now*, CarRadar settings, Hangfire dashboard |

## Development

Needs the .NET 10 SDK, Node 22 or 24, Docker (for PostgreSQL), and Chromium for Playwright.

```bash
docker run -d --name carradar-postgres -e POSTGRES_USER=root -e POSTGRES_PASSWORD=myPassword -e POSTGRES_DB=CarRadar -p 5432:5432 postgres:17
```

```bash
dotnet run --project src/CarRadar.DbMigrator
```

```bash
dotnet run --project src/CarRadar.HttpApi.Host
```

```bash
cd angular && npm install && npm start
```

The API runs on https://localhost:44301 and the portal on http://localhost:4200. In Debug builds e-mail is
only written to the log (the digest says so). Install Chromium once for Playwright from any built project
that references it:

```bash
pwsh test/CarRadar.Scraping.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

Tests (unit, adapter fixtures, and database tests on SQLite):

```bash
dotnet test CarRadar.slnx
```

### Layout

| Project | Holds |
|---|---|
| `CarRadar.Domain.Shared` | Enums, constants, texts (en/ar), error codes |
| `CarRadar.Domain` | Listings, sources, runs, lookups and their seed JSON, the normalizer, `ScrapeRunner`, `BestValueFinder`, the digest |
| `CarRadar.Application(.Contracts)` | Listings, lookups, sources, dashboard, settings services; digest e-mail and Telegram channels |
| `CarRadar.Scraping` | `PoliteHttpClient`, `HeadlessPageFetcher` (Playwright), robots.txt, the adapters, Hangfire schedule |
| `CarRadar.EntityFrameworkCore` | DbContext, mappings, migrations (PostgreSQL) |
| `CarRadar.HttpApi.Host` | The API host: OpenIddict, Hangfire server and dashboard, health checks, the 08:30 job |
| `angular/` | The portal |

### Adding a source

1. Add its name to `SourceNames` and a row to `SeedSourcesAsync` (base URL, strategy, page limit).
2. Write an adapter deriving from `ListingSiteAdapter`: build the result-page URL, fetch with
   `IPoliteHttpClient` or `IHeadlessPageFetcher`, parse result pages (and ad pages if needed) into
   `RawListing`s that copy what the site says and nothing more. Mark it
   `[ExposeServices(typeof(IListingSourceAdapter), ...)]`.
3. Save trimmed real pages as fixtures (remove personal data) and test the parser on them.
4. Switch it on in `Scraping:Adapters` and run it once from the Sources page with a page limit of 1.

Car makes, models and their spellings, and governorates, cities and theirs, live in
`src/CarRadar.Domain/Data/Seed/*.json`; the migrator adds new entries without touching existing data.

## Known limits

- Dubizzle is blocked by its bot check; its adapter has never seen a real results page.
- ContactCars result pages carry no location, gearbox or fuel; those stay empty.
- Messages written by the server (run notes, digest results) are in English in the Arabic UI.
- CarSemsar keeps very old ads; their "Updated" date is kept in the raw data.

## Licence

[MIT](LICENSE)
