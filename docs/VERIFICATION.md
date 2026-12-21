# Verification record

This record describes the local checks executed during implementation. The current hosted results are available in the [backend integration/full-stack workflow](https://github.com/namdkdev/moviq-testing-backend/actions/workflows/ci.yml) and [frontend workflow](https://github.com/namdkdev/moviq-testing-frontend/actions/workflows/ci.yml). Workflow YAML was parsed locally and its commands were exercised locally before publication. Hosted success is reported only from the actual run results. Production throughput has not been established.

## Functional checks

| Check | Result |
| --- | --- |
| Backend Release build, warnings treated as errors | Passed |
| PostgreSQL Testcontainers integration suite | 13 passed, 0 failed |
| Frontend TypeScript and ESLint | Passed, including type generation without a pre-existing .next directory |
| Frontend production build, including Docker image | Passed |
| Playwright end-to-end suite | 3 passed, 0 failed (Edge, desktop and 390px mobile) |
| Compose database/API/frontend startup | Passed |
| Empty-database migration and seed | Passed |
| Seed run twice on the same fresh database | Still 3 events, 23 registrations, 1 migration |
| PostgreSQL restart / data persistence | Passed: 33 registration rows before and after, API returned 503 then 200 |
| Identity sequence cache | PostgreSQL reports cache_size = 1 |
| Post-load capacity/waitlist/active-email SQL assertions | Passed |

The integration suite includes independent application hosts/DbContexts on a shared real PostgreSQL instance, lock isolation between events, 30 simultaneous registrations, concurrent cancellation, normalized-email ownership/idempotence, rejoining, injected promotion failure/rollback, closing rules, lock timeout, validation/pagination, and unavailable database classification. The two application hosts are within the integration test process; the benchmark uses one API container.

The browser suite uses two isolated cookie contexts for the full lifecycle and forges a cancellation from the other browser. It runs in a UTC+7 timezone, checks that there is no horizontal overflow at 390px, and creates its own fixtures. Early runs caught real layout/feedback issues, brittle timezone-name assertions and a restart-related transient failure; the final status above records the completed rerun, rather than counting earlier partial passes as complete.

## Local load baseline

Docker Desktop engine 29.6.2 on ARM64, 14 available virtual CPUs and 8,320,954,368 bytes (about 7.75 GiB) Docker memory. Containers have no explicit CPU/memory limits. One ASP.NET Core API container, PostgreSQL 18.3 and k6 1.5.0 share this local environment; API connection pool max is 40.

Four bounded closed-model runs lasted 60 seconds each. `many` distributes clients over 12 new events; `hot` directs them to one event. Capacity is 20 per event. Each iteration signs up with a unique test email, every third iteration cancels its own registration, then sleeps 150ms. The runs include confirmed and waitlisted registrations.

| Workload | Clients | HTTP requests | HTTP requests/s | Signup p95 | Signup p99 | HTTP failure rate |
| --- | --- | --- | --- | --- | --- | --- |
| hot | 100 | 24,058 | 397.6 | 303.27 ms | 364.66 ms | 0% |
| hot | 20 | 10,075 | 167.3 | 13.24 ms | 27.65 ms | 0% |
| many | 100 | 50,773 | 844.3 | 12.35 ms | 26.70 ms | 0% |
| many | 20 | 9,892 | 164.5 | 16.21 ms | 24.45 ms | 0% |

All k6 checks passed. Across these four runs there were 94,798 HTTP requests. Afterward, SQL assertions found no event above capacity, no free seat with an active waitlist, and no duplicate active normalized email. Generated benchmark fixtures were removed after validation; raw aggregate results are retained in [load-results](load-results).

HTTP throughput above includes signup, cancellation and setup requests. It is **not** a pure signup rate. Signup percentiles are the dedicated `signup_duration` trend. Measurements target the API on the Docker network, excluding the Next.js proxy, TLS, WAN/browser latency and rendering. Think time limits offered load; these runs do not find maximum sustainable throughput. No warmup was excluded; caches/pools warm between runs. Some local UI/build activity overlapped portions of measurement, so this is a development baseline, not an isolated comparative benchmark or an SLO.

The hot-event tail increases with contention and growing waitlists; event-row serialization is intentional to preserve capacity/FIFO. Profiling is needed to quantify the contribution of row-lock waits versus derived-position queries. CPU/memory snapshot during the hot run was roughly 47% CPU/142 MiB for the API and 82% CPU/157 MiB for PostgreSQL; these are point samples, not peak/average measurements. Pool-wait histograms, long soak tests and multi-machine/load-balancer behavior remain unmeasured.

After these baseline runs, transient-error classification, native runtime dependency support and frontend read recovery/mobile refinements were completed. The successful registration transaction design is the same; no claim is made that these baselines are a bit-for-bit benchmark of a future deployment image.

## Reproduce

See the backend README for the four k6 commands and `load-tests/check-invariants.sql`. Tests use an independent Testcontainers database. The UI runs at http://127.0.0.1:3000; application data persists on the Compose named volume. A browser session owns only its own registrations, and seed guests cannot be cancelled without their private session.

## Time record

Implementation session started at 2026-12-21 02:42 UTC. The implementation record was finalized at 2026-12-21 03:43 UTC, about 61 minutes elapsed. Earlier architecture discussions were not instrumented, so total assessment time cannot be accurately claimed from this session alone.
