# MOVIQ assessment submission

## Repositories and professional link

- [Backend source and README](https://github.com/namdkdev/moviq-testing-backend).
- [Frontend source and README](https://github.com/namdkdev/moviq-testing-frontend).
- [Candidate GitHub profile](https://github.com/namdkdev).
- [Part 1, original answers](PART-1.md).

## Run the application

Clone both repositories into sibling directories. From `moviq-testing-backend`, run `docker compose up --build`, then open **http://127.0.0.1:3000**. Docker/Compose and network access for the first build are required; host .NET/Node installations are unnecessary for this route. The app is supplied as runnable source; the loopback address is not a public deployment.

The first run creates PostgreSQL schema and three example events. One event is already full with two waiting attendees. Dates are relative to database initialization. Re-running seed is idempotent. Named-volume persistence keeps data across restarts. The README documents environment variables, ports and native developer/test commands.

## Two-browser acceptance walkthrough

1. In browser A, create an event in the future with capacity **1**.
2. Open its detail page and sign up with a name and email. Confirmed count becomes 1, seats left becomes 0.
3. Open the same URL in a private browser B, using a different email. The registration is waitlisted at position 1.
4. In A, cancel its own registration and confirm the dialog.
5. Focus or refresh B. Its registration is now confirmed and the waitlist is empty. A cancellation from a different browser session is rejected by the API.

Seed guests cannot be cancelled from an unrelated browser: the anonymous-session ownership check is intentional. Names are public; email addresses/session secrets are not returned in event details. There is no account login or email verification in this assessment scope.

## Required deliverables

| Requirement | Delivered evidence |
| --- | --- |
| Create event: title, date/time, capacity | API Events module and `/events/new` form |
| Detail page, available seats, attendees, waitlist | `/events/:id`, consistent snapshot DTO and public lists |
| Signup: confirmed when available, otherwise waitlisted with position | Transactional registration service and UI response |
| Cancel with automatic FIFO promotion | Single PostgreSQL transaction, integration and browser tests |
| A few important tests and rationale | Backend README explains 13 database integration tests; frontend contains 3 E2E scenarios |
| One command and seed data | `docker compose up --build`, migration/seed job and persistent volume |
| Source in Git with readable history | Two linked repositories, development commits retained |
| README setup, assumptions, decisions/trade-offs, unfinished scope, time | Backend README and linked verification/architecture documents |
| 2–3 actual AI corrections in README, plus independent checks | Backend README's AI usage section and `AI-USAGE.md` |
| Part 1 | `PART-1.md`, preserving all four supplied answers and adding professional links |

## Verification and remaining scope

Local verification passed 13 PostgreSQL integration tests and 3 Playwright scenarios, including independent browser ownership, FIFO promotion, mobile layout and timezone hydration. A fresh database migration and repeated seed produced exactly 3 events and 23 registrations. A database restart preserved the data and recovered through 503 to 200.

Four bounded local k6 runs generated 94,798 HTTP requests without a failed request. At 100 clients the measured mixed-request rate was about 844/s across 12 events and 398/s on one hot event. This is a development baseline, not maximum sustainable production throughput. See [methodology, raw data and limitations](VERIFICATION.md).

Live hosted checks: [backend integration/full-stack workflow](https://github.com/namdkdev/moviq-testing-backend/actions/workflows/ci.yml), [frontend workflow](https://github.com/namdkdev/moviq-testing-frontend/actions/workflows/ci.yml). Hosted status comes from those runs, not an assumption that local success guarantees CI success.

Initial implementation and local verification took approximately 61 minutes. Earlier architecture discussions were not timed, and this publishing/documentation follow-up is separate; no claim is made that all elapsed conversation time was coding time or that the total was under three hours.

Not implemented: accounts/organizer authorization, verified email/recovery, event editing/deletion, email/realtime notifications, monitoring export, distributed rate controls or a public hosted deployment. These are documented follow-ups; the requested event signup/cancellation flow is complete. No optional product feature beyond the small event overview is claimed.
