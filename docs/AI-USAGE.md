# AI usage notes

AI was used for implementation, UI, test scaffolding and documentation. The final behavior was checked with the compiler, real PostgreSQL integration tests, browser tests, rendered screenshots and bounded k6 runs. These are actual corrections from this session, not invented past incidents for the candidate's written answers.

## 1. The initial architecture did not match the requested stack

The first AI proposal combined Next.js backend routes and SQLite. The user selected .NET and PostgreSQL and supplied separate backend/frontend repositories. The architecture was revised to an ASP.NET Core API, EF/Npgsql, a separate Next.js UI and PostgreSQL event-row locks. The concurrency design was rewritten for READ COMMITTED with the count performed in a statement after acquiring the event lock. Database-backed concurrency tests checked this rather than assuming a stack change alone implied correctness or throughput.

## 2. Generated dependency configuration failed at the test boundary

The first project configuration referenced EF Design privately and relied on the Npgsql provider for runtime dependencies. The application compiled against EF 10.0.16 while the test project resolved runtime/relational 10.0.15. The build exposed assembly-version conflicts. Explicit aligned runtime/relational references were added, lockfiles were regenerated, and the solution was built in Release with warnings as errors. Test assertions were also corrected to distinguish expected error payloads from successful registration payloads.

## 3. Verification found stale feedback and a real transient-error handling gap

An early screenshot showed an attendee who had been promoted still seeing the older waitlist success notice. Refresh now clears stale notices and the booking card reflects the current confirmed state. The mobile test found a decorative star extending beyond the viewport; its position was constrained rather than hiding all horizontal overflow.

Restart testing additionally exposed PostgreSQL's terminated pooled connection exception wrapped by EF in InvalidOperationException. The first handler only matched the outer exception, producing a 500. The handler now inspects nested Npgsql transient failures and returns a retryable 503 without internal details. An integration test covers an unavailable database. The frontend retries only safe GET operations and offers a manual recovery action; writes are not blindly retried.

## Things checked independently

- Generated migration SQL, partial unique index and actual PostgreSQL sequence cache 1.
- Event lock ordering, count-after-lock snapshot semantics and atomic cancellation/promotion.
- Trigger-injected promotion failure with rollback, concurrent requests and separate database connections.
- Cookies/Origin through the actual frontend proxy, forged cancellation from a separate browser and exclusion of email/session fields from JSON.
- Browser-local timezone rendering and hydration, including canonical timezone aliases.
- Production container builds, clean-database migration, idempotent seed, persistence and measured request errors/invariants after load.

No throughput number was accepted from AI speculation. The measured report identifies the environment, workload and limits. Part 1 was preserved verbatim from the user's supplied answers; no personal experience was invented or substituted.
