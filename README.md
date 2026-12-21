# Seats

A small event signup app built for the MOVIQ assessment. Organizers create limited-capacity events; attendees receive a confirmed seat or a FIFO waitlist position. Cancelling a confirmed registration promotes the next person in the same PostgreSQL transaction.

Backend: **ASP.NET Core / .NET 10, EF Core 10, Npgsql, PostgreSQL 18**. Frontend: **Next.js / TypeScript**, in [moviq-testing-frontend](https://github.com/namdkdev/moviq-testing-frontend).

[![Backend and full-stack checks](https://github.com/namdkdev/moviq-testing-backend/actions/workflows/ci.yml/badge.svg)](https://github.com/namdkdev/moviq-testing-backend/actions/workflows/ci.yml)

## Assessment submission

| Required item | Location |
| --- | --- |
| Working app, one command, seed data | Quick start below; Docker Compose includes API, UI, PostgreSQL, migrations and seed |
| Source and readable history | This repository and the linked frontend repository |
| Setup, assumptions, decisions, trade-offs and next steps | This README and [architecture](docs/ARCHITECTURE.md) |
| Actual time spent | Approximately 61 minutes for the initial implementation/local verification; earlier planning was not timed. See [time record](docs/VERIFICATION.md#time-record) |
| 2–3 concrete AI corrections and independent checks | [AI usage section](#ai-usage) below, with a detailed log linked there |
| Part 1 and professional links | [Original written answers and GitHub profile](docs/PART-1.md) |

Start with [the submission guide](docs/SUBMISSION.md) for a two-browser walkthrough and a requirement-by-requirement checklist. [UI screenshots](https://github.com/namdkdev/moviq-testing-frontend/tree/main/docs/screenshots) use fictitious demo data.


## Run with one command

Requires Docker with Compose and both source directories next to each other:

```text
Coding/
  moviq-testing-backend/
  moviq-testing-frontend/
```

Clone both repositories next to each other, or extract the supplied source archive:

```sh
git clone https://github.com/namdkdev/moviq-testing-backend.git
git clone https://github.com/namdkdev/moviq-testing-frontend.git
cd moviq-testing-backend
```

Then start the complete application with one command:

```sh
docker compose up --build
```

Open **[http://127.0.0.1:3000](http://127.0.0.1:3000)**. Use this exact origin for local testing. The first build downloads dependencies and images. Compose waits for PostgreSQL, runs migrations/seed in a one-shot job, starts the API and then the frontend. .NET/Node are not required on the host for this path.

The database uses a persistent named volume. `docker compose stop` stops this project; `docker compose up -d` starts it again with the existing data. Both runtime containers use non-root users. Base images are pinned by digest; application dependencies have lockfiles.

Three seeded events are dated relative to the first initialization: one with available seats, one full with two waiting guests, and another with available seats. Seed data is idempotent and does not overwrite events on restart. Seed attendees have no publicly usable cancellation credentials. To try promotion, create an event with capacity 1, register in browser A, waitlist in a private browser B, cancel in A and refresh B.

Local endpoints:

| Address | Purpose |
| --- | --- |
| `http://127.0.0.1:3000` | Frontend and same-origin `/api` proxy |
| `http://127.0.0.1:5080/openapi/v1.json` | Generated OpenAPI contract |
| `http://127.0.0.1:5080/api/health/ready` | Database/schema readiness |
| `http://127.0.0.1:5080/api/health/live` | Process liveness |
| `127.0.0.1:55432` | PostgreSQL for local developer tooling |

Ports bind only to IPv4 loopback. `localhost` can resolve to a different IPv6 service on an existing development machine; the documented URL avoids that ambiguity. API and database host ports are development conveniences; containers communicate over the Compose network.

Copy `.env.example` to `.env` to change ports, `APP_ORIGIN` or the local database password. The checked-in default password is a development fixture, not a production secret. If `WEB_PORT` changes, set `APP_ORIGIN` to the matching scheme, host and port. The frontend proxy's upstream is fixed at build time through `INTERNAL_API_URL`; rebuild to change it.

## Developer workflow

Requires .NET 10 SDK and a running PostgreSQL. To use the Compose database with host-side API development:

```sh
docker compose up -d db
dotnet tool restore
```

Set `ConnectionStrings__Seats` to `Host=127.0.0.1;Port=55432;Database=seats;Username=seats;Password=seats-local-development;Maximum Pool Size=40;Timeout=5;Command Timeout=10`, matching any `.env` overrides. Then:

```sh
dotnet run --project src/Seats.Api -- --setup
dotnet run --project src/Seats.Api -- --urls http://127.0.0.1:5080
```

Stop the Compose API first if using the same port. The frontend README covers host-side Next.js development. `--migrate` applies only migrations; `--setup` applies migrations and seed. A fresh PostgreSQL database can produce an EF history-table probe log before the initial migration; successful job exit and subsequent readiness determine success.

## Correctness decisions

- Every signup/cancellation takes `SELECT ... FOR UPDATE` on its parent event in a READ COMMITTED transaction **before** counting or changing registrations. Counts and waitlist selection run as later statements, seeing the previous lock holder's commit.
- The lock is per event and held by PostgreSQL, so other events can proceed and independent API processes share the same protection. Application memory locks are not used.
- Cancellation and promotion commit together. A failed promotion rolls cancellation back. Cancelling a waiting/already-cancelled registration never promotes another person.
- FIFO uses identity IDs allocated after acquiring the event lock. The sequence uses cache 1; IDs may have gaps. Do not preallocate IDs or change this sequence contract without revisiting FIFO.
- A partial unique index enforces one active normalized email per event. The service trims/lowercases email without provider-specific dot/plus rewriting.
- Seat counts and waitlist positions are derived. Event details use a read-only REPEATABLE READ snapshot and return private, non-cacheable DTOs.
- Explicit transaction retry is bounded and limited to deadlock/serialization failures. There is no blind network retry of writes or uncertain commits. Frontend automatic retries apply only to GET requests on network/502/503/504 failures.
- Query/lock timeouts and a bounded Npgsql pool prevent an unbounded request backlog. Pool size defaults to 40 per API container; size the total across replicas against PostgreSQL's connection budget.

## Assumptions and security

This assessment has no account system. Event creation is public. A random HttpOnly, SameSite=Strict browser cookie owns registrations; the database stores its SHA-256 digest. Email entry alone does not grant cancellation rights. The cookie is created when browsing event data, before signup where possible. Clearing the cookie or changing browser loses cancellation access; there is no email recovery. An email address is not verified.

Names are public; emails and session material are excluded from responses/logs. API mutation requests require JSON and the configured Origin. Cookies are Secure with an HTTPS `APP_ORIGIN`. The frontend proxy retains Origin/cookies/Set-Cookie and does not implement booking logic. SQL parameters and React text rendering protect the database/UI boundaries. Error responses contain stable codes and trace IDs, not stack traces or connection details.

Capacity is 1–10,000; title 1–150 characters, name 1–100 and email at most 254. Dates must include an offset and be in the future. The API normalizes UTC into `timestamptz`. New signups/cancellations stop at event start; successful existing retries remain idempotent. Rejoining after cancellation creates a new registration at the back of a full event's queue. Registration IDs are JSON strings to preserve `bigint` precision in JavaScript.

## Tests and why they matter

```sh
dotnet restore Seats.sln --locked-mode
dotnet build Seats.sln --configuration Release --no-restore --warnaserror
dotnet test Seats.sln --configuration Release --no-build
```

Tests require Docker; Testcontainers provisions a separate PostgreSQL 18.3 database and removes it afterward. They never point at the demo database. The 13 integration tests cover capacity/FIFO, waitlist cancellation, repeated requests, browser ownership, rejoining, parallel signups across two independent application hosts, simultaneous cancellation, signup versus cancellation, independent event locks, injected promotion failure/rollback, event closing, lock timeout, validation/pagination and wrapped transient database failures.

The concurrency tests use separate HTTP requests/DbContexts against a real database; EF InMemory is not used. The rollback test injects a PostgreSQL trigger failure. A held event lock tests that another event can still complete. Two application hosts in the integration suite share a database; the load results below use one API container.

The frontend has Playwright tests for responsive layouts, timezone hydration, creation/signup/waitlist/promotion with two isolated browser contexts, forged cancellation and response privacy. See its README for commands. The backend workflow runs the PostgreSQL integration suite and a full-stack Chromium E2E job that checks out the frontend. The frontend workflow checks its own lint, types and production build. See [backend CI](https://github.com/namdkdev/moviq-testing-backend/actions/workflows/ci.yml) and [frontend CI](https://github.com/namdkdev/moviq-testing-frontend/actions/workflows/ci.yml) for live hosted results.

## AI usage

AI assisted implementation, tests, UI and documentation. Three concrete corrections were made during this project:

1. **Dependency versions:** the first generated project relied on a private EF Design reference and Npgsql's transitive runtime dependencies. The test build resolved EF 10.0.15 while the app compiled against 10.0.16. Explicit matching EF Core/Relational references and lockfiles corrected the assembly conflict; the Release build and PostgreSQL tests then passed.
2. **Promotion feedback:** the first UI refresh updated the attendee's status but retained the earlier waitlist success notice. A rendered screenshot exposed contradictory feedback. The notice is now cleared on refresh/focus and the booking card uses the current registration state; browser tests cover the two-context promotion flow.
3. **Transient database errors:** the first handler inspected only the outer exception, so an EF-wrapped PostgreSQL shutdown error became HTTP 500. Restart testing exposed this. Nested transient Npgsql errors now become retryable 503 responses; a database-unavailable integration test verifies this. Only safe frontend GET requests retry automatically, never writes or uncertain commits.

I did not rely on generated code alone for transaction correctness: validation used PostgreSQL locks/indexes, simultaneous HTTP requests, an injected promotion failure to prove rollback, two isolated browser sessions for ownership/privacy, timezone rendering and actual container startup. Load numbers were measured rather than estimated by AI. See the [detailed AI log](docs/AI-USAGE.md).

One small extra is the upcoming-events overview with keyset pagination: it makes seeded/new events discoverable without copying detail URLs. Booking correctness remained the priority.

## Load checks

With the application already running:

```sh
WORKLOAD=many VUS=20 DURATION=60s docker compose --profile load run --rm --no-deps load
WORKLOAD=hot VUS=20 DURATION=60s docker compose --profile load run --rm --no-deps load
WORKLOAD=many VUS=100 DURATION=60s docker compose --profile load run --rm --no-deps load
WORKLOAD=hot VUS=100 DURATION=60s docker compose --profile load run --rm --no-deps load
docker compose exec -T db psql -U seats -d seats -v ON_ERROR_STOP=1 -f - < load-tests/check-invariants.sql
```

These commands create generated event/registration fixtures. Results are written to ignored `artifacts/load/`. `many` uses 12 events; `hot` uses one. Every third iteration cancels its own registration and each iteration has 150 ms think time. `--no-deps` avoids restarting the API while measuring. The included [verification report](docs/VERIFICATION.md) and [raw measurements](docs/load-results) distinguish local baselines from a production capacity claim.

## Source and documentation

- `src/Seats.Api/Modules`: Events and Registrations services/contracts.
- `Infrastructure/Persistence`: EF mapping, migrations and seed.
- `Infrastructure/Security`: anonymous browser-session ownership.
- `tests/Seats.IntegrationTests`: PostgreSQL/Testcontainers tests.
- [Architecture](docs/ARCHITECTURE.md), [Part 1](docs/PART-1.md), [AI usage notes](docs/AI-USAGE.md), [verification](docs/VERIFICATION.md).
- [Generated SQL](db/schema.sql) comes from EF migrations. Migrations are authoritative; do not apply the script a second time to an existing database.

## Trade-offs and next steps

The backend is a modular monolith in one .NET project, with a separately deployable frontend. This keeps the atomic booking operation easy to review and avoids distributed transactions. Event creation and cancellation are complete for the stated assessment scope. No account management, organizer authorization, verified email, recovery links, editing/deleting events, email delivery or push updates is included. Add these before public production operation.

A hot event deliberately serializes seat allocation. Long waitlists also make derived positions more expensive; profile before adding transactional counters or a queue sequence. Attendee/waitlist responses are complete lists for the bounded demo; paginate them for larger deployments while preserving absolute positions. Event listing already uses keyset pagination.

Custom .NET Meter histograms record lock wait/transaction duration, but an exporter/dashboard is not installed. The report does not claim measured pool-wait or end-to-end Internet latency. Next steps are observability export, controlled soak tests, distributed admission/rate controls and email/account ownership. Redis, microservices and background promotion workers are intentionally unnecessary for the current transaction.

Implementation timing and the exact local verification record are in [VERIFICATION.md](docs/VERIFICATION.md). Earlier architecture sessions were not timed, so no total under-three-hour claim is made. The written Part 1 remains the user's own supplied text.
