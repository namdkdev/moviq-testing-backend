# Seats - Kiến trúc .NET và PostgreSQL

**Trạng thái:** đã triển khai backend .NET/PostgreSQL và frontend Next.js ở hai repository riêng, có Compose, migration, seed và kiểm thử. Xem [README](../README.md) và [kết quả xác minh](VERIFICATION.md) để chạy và kiểm tra. Những quy tắc nghiệp vụ ngoài đề vẫn là giả định được ghi rõ bên dưới.

## 1. Phạm vi

PDF do người dùng chỉ định yêu cầu tạo sự kiện giới hạn chỗ, đăng ký bằng tên/email, danh sách chờ có vị trí và tự đôn người đầu hàng khi có người hủy. Bài assessment có ngân sách tối đa 3 giờ và yêu cầu ứng dụng chạy được, source, README, test quan trọng, AI usage notes và Part 1.

Phạm vi hiện tại bao gồm ứng dụng chạy được theo kiến trúc đã thống nhất, các test quan trọng và bộ tài liệu bàn giao. Part 1 giữ nguyên nội dung người dùng cung cấp.

| Yêu cầu | Thành phần |
| --- | --- |
| Tạo event có title, date/time, capacity | Events module trong .NET API + form frontend |
| Chi tiết, ghế còn, attendee và waitlist | API trả snapshot nhất quán + trang chi tiết |
| Còn ghế thì confirmed, đầy thì waitlisted | Registrations module + transaction khóa event |
| Hủy và đôn người đầu hàng | Một transaction PostgreSQL cho cả hai thay đổi |
| Test quan trọng | xUnit + Testcontainers PostgreSQL |
| Một lệnh chạy và seed | Compose điều phối frontend, API, PostgreSQL và migration |
| Source và tài liệu bàn giao | Hai repository của người dùng, README và Part 1 |

## 2. Giả định nghiệp vụ

| Chủ đề | Quy tắc |
| --- | --- |
| Tài khoản | Assessment chưa có đăng nhập; ai mở app cũng có thể tạo event. |
| Quyền hủy | Chỉ phiên trình duyệt đã đăng ký được hủy bản ghi đó, backend kiểm tra. |
| Mất phiên | Xóa cookie, hết hạn hoặc đổi thiết bị thì chưa khôi phục được quyền hủy. |
| Email | Trim + lowercase, một đăng ký active/email/event; không bỏ dấu chấm hoặc `+tag`. |
| Đăng ký lại | Sau khi hủy, tạo bản ghi mới và vào cuối hàng nếu event đầy. |
| FIFO | ID tăng dần trong từng event, được cấp sau khi lấy khóa event; không theo thời điểm bấm nút. |
| Giờ bắt đầu | Ngừng đăng ký/hủy mới khi đến giờ; retry của thao tác đã hoàn thành vẫn trả kết quả cũ. |
| Sức chứa | Số nguyên 1-10.000; chưa hỗ trợ sửa sức chứa, sửa hoặc xóa event. |
| Ngày giờ | Nhận ISO 8601 có offset, chuẩn hóa UTC; DB dùng `timestamptz`; UI hiển thị kèm múi giờ. |
| Danh sách | Công khai tên/trạng thái, không công khai email hoặc thông tin phiên. |
| Thông báo | Cập nhật khi tải/làm mới trang; chưa có email, push hoặc realtime. |

Title tối đa 150 ký tự, name 100, email 254. Backend trim title/name, từ chối chuỗi rỗng và kiểm tra định dạng email. Một phiên có thể đăng ký nhiều email; phiên chưa chứng minh quyền sở hữu email.

## 3. Stack và ranh giới

Backend là **modular monolith** với module Events và Registrations, triển khai độc lập với frontend. Hai nghiệp vụ dùng chung transaction nên chưa cần chia thành microservice.

| Thành phần | Công nghệ | Quyết định |
| --- | --- | --- |
| Backend | .NET 10 LTS, ASP.NET Core Web API | Minimal APIs, endpoint mỏng, service giữ nghiệp vụ. |
| Data access | EF Core 10 + Npgsql provider 10 | CRUD/migration bằng EF; SQL có tham số cho khóa trong cùng transaction. |
| Database | PostgreSQL 18 | Khóa hàng event, transaction, partial unique index và connection pooling. |
| Frontend | Next.js App Router + TypeScript | UI/routing trong repo riêng; gọi API .NET qua `/api`. |
| Validation | Backend DTO validation; Zod cho form | Backend quyết định tính hợp lệ; không chia sẻ schema TypeScript vào .NET. |
| API contract | OpenAPI từ backend | Sinh TypeScript client/types khi triển khai. |
| UI styling | CSS tokens và global CSS | Các màn hình nhỏ dùng chung token; không thêm framework UI. |
| Backend test | xUnit + Testcontainers.PostgreSql | Kiểm tra transaction/cạnh tranh trên PostgreSQL thật. |
| Frontend test | Playwright E2E | Kiểm tra form, mobile, hai browser context và toàn bộ luồng. |
| Đo tải | k6 | Throughput, p95/p99, lỗi, lock wait và connection usage. |
| Chạy app | Docker Compose | Frontend + API + DB, migration job trước API. |

.NET 10 là LTS theo [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). Npgsql có [provider 10 cho EF Core 10](https://www.npgsql.org/efcore/release-notes/10.0.html). SDK/tool/package có phiên bản cụ thể, image nền được pin digest và dependency có lockfile. PostgreSQL 18 là major cố định cho thiết kế, không phải tuyên bố đây là phiên bản mới nhất.

```mermaid
flowchart TB
    B["Browser"]
    FE["Frontend repo - Next.js UI and API proxy"]
    subgraph API ["Backend repo - ASP.NET Core Web API"]
        HTTP["Endpoints and validation"]
        EVENTS["Events module"]
        REGS["Registrations module"]
        DATA["EF Core and Npgsql transaction"]
    end
    DB[("PostgreSQL")]
    B --> FE
    FE -->|"Proxy /api with cookies"| HTTP
    HTTP --> EVENTS
    HTTP --> REGS
    EVENTS --> DATA
    REGS --> DATA
    DATA --> DB
```

Browser dùng một public origin. Frontend proxy `/api/*` đến API qua private network, giữ cookie/Set-Cookie và Origin để backend kiểm tra. Có thể dùng [Next.js external rewrites](https://nextjs.org/docs/app/api-reference/config/next-config-js/rewrites). Proxy chỉ chuyển HTTP; nghiệp vụ cấp ghế nằm ở .NET.

## 4. Repository và thư mục mục tiêu

- Backend: [namdkdev/moviq-testing-backend](https://github.com/namdkdev/moviq-testing-backend).
- Frontend: [namdkdev/moviq-testing-frontend](https://github.com/namdkdev/moviq-testing-frontend).

```text
Coding/
  moviq-seats/                          # Bộ tài liệu hiện tại
    README.md
    docs/{PART-1,ARCHITECTURE}.md
    db/schema.sql                      # PostgreSQL DDL tham chiếu
  moviq-testing-backend/                # Đã triển khai
    Seats.sln
    src/Seats.Api/
      Program.cs
      Modules/
        Events/{Endpoints,Service,Contracts}.cs
        Registrations/{Endpoints,Service,Contracts}.cs
      Infrastructure/
        Persistence/{SeatsDbContext,Event,Registration}.cs
        Persistence/Migrations/
        Security/AnonymousSession.cs
        Http/ExceptionHandler.cs
      appsettings.json
    tests/Seats.IntegrationTests/
    load-tests/
    docs/{ARCHITECTURE,PART-1}.md
    db/schema.sql
    Dockerfile
    compose.yaml                       # Điều phối cả hai repo
    README.md
  moviq-testing-frontend/               # Đã triển khai
    src/app/page.tsx
    src/app/events/new/page.tsx
    src/app/events/[eventId]/page.tsx
    src/components/
    src/lib/api/                       # Generated client + wrapper
    next.config.ts                     # Proxy /api đến .NET
    Dockerfile
    package.json
    package-lock.json
    README.md
```

Một project .NET phân module là đủ cho phạm vi này; chưa cần nhiều assembly hoặc generic repository. DbContext scoped theo request, không dùng chung giữa request, không chạy query song song trên cùng context. Service sở hữu transaction, các bước không commit riêng. Npgsql connection pooling và EF DbContext pooling là hai cơ chế khác nhau; cấu hình connection pool trước, chỉ thêm DbContext pooling sau khi đo và kiểm tra state.

## 5. Mô hình dữ liệu PostgreSQL

```mermaid
erDiagram
    EVENTS ||--o{ REGISTRATIONS : contains
    EVENTS {
        uuid id PK
        varchar title
        timestamptz starts_at
        integer capacity
        timestamptz created_at
    }
    REGISTRATIONS {
        bigint id PK
        uuid event_id FK
        varchar name
        varchar email_normalized
        varchar owner_session_hash
        varchar status
        timestamptz created_at
        timestamptz cancelled_at
    }
```

[db/schema.sql](../db/schema.sql) là DDL tham chiếu. EF migrations quản lý schema, SQL được xuất từ migration; không chạy cả DDL và migration lên DB đã có bảng.

- Event ID: UUID do .NET sinh. Registration ID: `bigint GENERATED ALWAYS AS IDENTITY (CACHE 1)`, cấp tại INSERT sau khi khóa event. Không lấy sequence trước khóa, không cấp ID từ client hoặc đổi sequence cache trong thiết kế FIFO này. Khoảng trống ID do rollback không ảnh hưởng thứ tự.
- Trạng thái `CONFIRMED`, `WAITLISTED`, `CANCELLED`; lưu bản ghi hủy để retry và kiểm tra lịch sử cơ bản.
- Partial unique index `(event_id, email_normalized)` áp dụng cho active registration; index `(event_id, status, id)` phục vụ đếm confirmed và chọn đầu waitlist.
- `seats_left = capacity - confirmed_count`; position là thứ hạng 1-based trong WAITLISTED theo ID. Không lưu hai giá trị suy ra này.
- `timestamptz` lưu thời điểm, không giữ múi giờ gốc. .NET gửi/đọc UTC qua Npgsql.
- Registration ID dùng `long` trong .NET và **chuỗi trong JSON/TypeScript**, tránh mất chính xác khi vượt số nguyên an toàn của JavaScript.

FK/CHECK/UNIQUE bảo vệ cấu trúc. **DDL một mình không chống overbooking**: giới hạn confirmed liên quan nhiều hàng phải do service và giao thức khóa bảo đảm. Mọi đường ghi, kể cả công cụ quản trị tương lai, phải khóa event trước.

## 6. Bất biến nghiệp vụ

1. `0 <= confirmed_count <= capacity` sau mỗi commit.
2. Một email có tối đa một active registration/event.
3. Với dữ liệu đầu vào hợp lệ, sau thao tác thành công không có ghế trống khi còn WAITLISTED.
4. Hủy một CONFIRMED đôn tối đa một WAITLISTED có ID nhỏ nhất.
5. Hủy WAITLISTED hoặc retry CANCELLED không đôn thêm người.
6. Hủy và promotion cùng thành công hoặc cùng rollback.
7. Chỉ phiên sở hữu được hủy; nhập đúng email không cấp quyền với đăng ký đã có.

Luồng trạng thái: đăng ký mới -> CONFIRMED/WAITLISTED; WAITLISTED -> CONFIRMED; hai trạng thái active -> CANCELLED. CANCELLED kết thúc bản ghi; đăng ký lại tạo hàng mới.

## 7. Transaction và xử lý đồng thời

### 7.0. Khóa theo event

Mọi đăng ký/hủy dùng transaction **READ COMMITTED**, chạy SQL có tham số:

```sql
SELECT id, title, starts_at, capacity
FROM events
WHERE id = @event_id
FOR UPDATE;
```

Lấy khóa **trước khi** đếm ghế, kiểm tra đăng ký active, cấp ID hoặc thay đổi registration. Các truy vấn còn lại là statement kế tiếp trong cùng transaction/connection. Với READ COMMITTED, chúng thấy dữ liệu đã commit của request trước. Không gộp khóa và đếm ghế vào một statement/CTE có snapshot cũ khi vừa phải chờ khóa. Xem [PostgreSQL row locks](https://www.postgresql.org/docs/18/explicit-locking.html#LOCKING-ROWS) và [READ COMMITTED](https://www.postgresql.org/docs/18/transaction-iso.html#XACT-READ-COMMITTED).

Các request cùng event lần lượt giữ khóa đến commit/rollback. Event khác có thể ghi song song, vẫn chia sẻ CPU/I/O/connection pool. Khóa ở PostgreSQL có hiệu lực giữa nhiều API instance; không dùng `lock`/SemaphoreSlim trong RAM để bảo vệ số ghế.

- Thứ tự khóa luôn là event trước, registration sau. Nếu tương lai có thao tác nhiều event thì khóa theo một thứ tự ID thống nhất.
- Không dùng `SKIP LOCKED` để chọn người đầu hàng vì có thể bỏ qua người chờ sớm nhất.
- Async I/O với CancellationToken xuyên suốt, không dùng `.Result`/`.Wait()`, không gọi HTTP/email trong transaction.
- Cấu hình ban đầu: `SET LOCAL lock_timeout = '3s'`, `SET LOCAL statement_timeout = '5s'`. Request/proxy budget phải phù hợp và lớn hơn DB budget; đo rồi điều chỉnh.
- Lock timeout `55P03`: rollback, trả `503 DB_BUSY` và `Retry-After: 1`. Unique violation `23505` đúng index email: rollback, ánh xạ lỗi nghiệp vụ; không gom mọi lỗi DB thành trùng email.
- Deadlock `40P01` hoặc serialization failure `40001` nếu có: rollback rồi có thể retry toàn bộ transaction tối đa 2 lần, có jitter trong request budget. Không retry một statement trong transaction đã lỗi.
- Commit không rõ kết quả do mất kết nối: không tự lặp mù; client dùng retry email/phiên hoặc ID hủy để đọc lại kết quả.

Trong EF: `BeginTransactionAsync(IsolationLevel.ReadCommitted)` bao trùm SQL khóa có tham số, query, `SaveChangesAsync`, rồi `CommitAsync`. Dùng cùng DbConnection/DbTransaction. Nếu bật EF execution strategy, tích hợp transaction delegate theo [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions); không lồng hai cơ chế retry độc lập.

### 7.1. Đăng ký

```text
validate DTO và IDs, lấy/tạo token phiên, chuẩn hóa email
BEGIN ISOLATION LEVEL READ COMMITTED
  SET LOCAL lock_timeout và statement_timeout
  SELECT event FOR UPDATE
  không có event -> NOT_FOUND
  đọc active registration cùng email sau khi đã lấy khóa
    cùng phiên -> trả bản ghi hiện có, không đổi tên/quyền
    khác phiên -> EMAIL_ALREADY_REGISTERED
  đăng ký mới: kiểm tra starts_at > clock_timestamp()
  đếm CONFIRMED bằng statement sau khóa
  count < capacity -> tạo CONFIRMED
  còn lại -> tạo WAITLISTED
  SaveChangesAsync, ID cấp tại INSERT sau khóa
  tính vị trí nếu WAITLISTED
COMMIT
trả kết quả, Set-Cookie nếu tạo phiên mới
```

Retry cùng email/phiên trả bản ghi hiện có kể cả khi event vừa bắt đầu, vì không đăng ký mới. Kiểm tra thời gian sau khi chờ khóa bằng `clock_timestamp()`, tránh dùng thời gian bắt đầu transaction đã cũ.

### 7.2. Hủy đăng ký

```text
validate IDs, yêu cầu cookie phiên
BEGIN ISOLATION LEVEL READ COMMITTED
  SET LOCAL lock_timeout và statement_timeout
  SELECT event FOR UPDATE
  không có event -> NOT_FOUND
  đọc registration theo eventId, registrationId và owner_session_hash
  không tìm thấy -> NOT_FOUND
  đã CANCELLED -> trả thành công idempotent, không đôn ai
  kiểm tra starts_at > clock_timestamp()
  đổi thành CANCELLED và đặt cancelled_at
  nếu trạng thái cũ là CONFIRMED:
    chọn WAITLISTED ORDER BY id ASC LIMIT 1
    nếu có -> đổi người đó thành CONFIRMED
  SaveChangesAsync
COMMIT
trả CANCELLED, frontend tải lại snapshot
```

Không trả dữ liệu riêng tư của người được đôn trong response hủy. Khóa event giữ xuyên suốt giúp đăng ký mới không vượt người đã chờ.

```mermaid
sequenceDiagram
    participant A as Attendee
    participant API as ASP.NET Core API
    participant S as Registrations service
    participant DB as PostgreSQL
    A->>API: POST cancel with cookie
    API->>S: Cancel registration
    S->>DB: BEGIN READ COMMITTED
    S->>DB: SELECT event FOR UPDATE
    S->>DB: Verify owner and current status
    S->>DB: Set registration to CANCELLED
    S->>DB: Promote first WAITLISTED if applicable
    S->>DB: COMMIT
    S-->>API: CANCELLED
    API-->>A: HTTP 200, refresh event
```

Sơ đồ minh họa nhánh hủy confirmed có thể cần promotion; retry, lỗi và hủy waitlisted theo pseudocode. Message Mermaid không chứa dấu chấm phẩy chưa escape.

### 7.3. Snapshot khi đọc

Chi tiết event lấy event, attendees, waitlist và quyền phiên trong transaction **REPEATABLE READ READ ONLY**, hoặc một SQL statement trả toàn bộ snapshot. READ COMMITTED với nhiều SELECT riêng không bảo đảm các danh sách và số ghế cùng thời điểm. Read transaction không lấy `FOR UPDATE`, kết thúc ngay khi tạo xong DTO.

Đọc primary để thấy thay đổi vừa commit; chưa dùng read replica cho trang đăng ký. Response cá nhân hóa đặt `Cache-Control: private, no-store`; frontend không cache chung. Tải lại sau mutation, khi quay lại tab hoặc bấm làm mới; không tự xác nhận ghế trước phản hồi API.

## 8. HTTP API contract

Prefix `/api`, JSON, một public origin qua proxy frontend. Event ID là UUID string; registration ID là decimal string; thời gian ISO 8601 UTC.

| Method và endpoint | Input | Thành công |
| --- | --- | --- |
| GET `/events` | limit mặc định 20/tối đa 100, cursor tùy chọn | 200 `{ events, nextCursor }` |
| POST `/events` | `{ title, startsAt, capacity }` | 201 `{ event }` |
| GET `/events/:eventId` | Cookie nếu có | 200 `{ event, attendees, waitlist, myRegistrations, asOf }` |
| POST `/events/:eventId/registrations` | `{ name, email }` | 201 mới, 200 retry cùng email/phiên |
| POST `/events/:eventId/registrations/:registrationId/cancel` | Cookie và JSON `{}` | 200 `{ registration: { id, status: "CANCELLED" } }` |
| GET `/health/live` | Không | 200 nếu tiến trình sống |
| GET `/health/ready` | Không | 200 nếu schema/DB sẵn sàng, nếu không 503 |

```json
{
  "event": {
    "id": "e720a80f-a873-4dd7-a920-943c36d59ee0",
    "title": "Seats Demo",
    "startsAt": "2027-01-15T12:00:00Z",
    "capacity": 1,
    "seatsLeft": 0,
    "registrationOpen": true
  },
  "attendees": [{ "id": "1", "name": "An" }],
  "waitlist": [{ "id": "2", "name": "Binh", "position": 1 }],
  "myRegistrations": [{ "id": "2", "status": "WAITLISTED", "canCancel": true }],
  "asOf": "2027-01-01T09:00:00Z"
}
```

Ngày giờ chỉ minh họa. `myRegistrations` chỉ gồm active registration thuộc phiên. Kết quả signup: `{ registration: { id, status, waitlistPosition } }`, position là `null` khi confirmed và phản ánh thời điểm snapshot khi chờ.

Lỗi: `{ error: { code, message, fields? }, traceId }`:

| HTTP | Code | Trường hợp |
| --- | --- | --- |
| 400 | INVALID_JSON / VALIDATION_ERROR | Body, ID, ngày giờ hoặc capacity sai |
| 403 | INVALID_ORIGIN | Mutation từ origin sai/thiếu |
| 404 | NOT_FOUND | Event không có hoặc registration không thuộc phiên |
| 409 | EMAIL_ALREADY_REGISTERED / EVENT_STARTED | Trùng email khác phiên hoặc thao tác mới sau giờ bắt đầu |
| 413 | PAYLOAD_TOO_LARGE | Body trên 16 KiB |
| 503 | DB_BUSY / TEMPORARILY_UNAVAILABLE | Hết thời gian chờ khóa/tài nguyên DB |
| 500 | INTERNAL_ERROR | Không trả SQL hoặc stack trace |

Event đầy là kết quả WAITLISTED bình thường. OpenAPI mô tả ID string, cookie, response/lỗi. Cursor event theo `(starts_at, id)`. Attendee/waitlist hiện trả đủ cho assessment; nếu response lớn, bước tiếp theo là phân trang hai danh sách, vẫn tính position trên toàn hàng chờ.

## 9. Phiên và dữ liệu

- .NET dùng `RandomNumberGenerator.GetBytes(32)` sinh token và `SHA256.HashData` lưu digest hex lowercase trên registration. Cookie mang token gốc, không trả trong JSON/URL.
- Cookie `seats_session`: HttpOnly, SameSite=Strict, Path=/, tối đa 30 ngày, Secure trên HTTPS. Localhost HTTP có cấu hình development; không lưu token ở localStorage.
- Mutation yêu cầu JSON, đối chiếu Origin với `APP_ORIGIN`, từ chối origin lạ/thiếu. Proxy giữ Origin, cookie và Set-Cookie. Cùng public origin nên chưa cần mở CORS.
- Chỉ tin forwarded headers từ proxy được cấu hình tin cậy, không suy public origin từ header client tùy ý.
- Backend validation, SQL có tham số, React render text; không serialize nguyên entity DB. Email/token/cookie/digest không xuất hiện trong public DTO hoặc log.
- Thông báo tên sẽ công khai trước khi signup, seed dùng dữ liệu giả.
- Không giữ session nghiệp vụ trong RAM, cookie dùng được qua nhiều API instance cùng DB. Mất cookie hoặc mất phản hồi lần đầu trước khi nhận cookie vẫn chưa có recovery.

Xác minh email, tài khoản organizer và chống spam phân tán là phần tiếp theo trước khi mở vận hành công khai thực tế.

## 10. UI

1. `/`: event sắp diễn ra, ngày giờ, ghế còn, tạo event và tải thêm danh sách.
2. `/events/new`: title, datetime kèm múi giờ, capacity, lỗi từng trường; thành công mở chi tiết.
3. `/events/:id`: thông tin, confirmed, waitlist có số thứ tự, form signup, kết quả, nút hủy của phiên và xác nhận hủy.

Loading/empty/error đầy đủ, giữ form khi lỗi tạm thời, chặn submit lặp khi đang gửi. Khóa thao tác khi event bắt đầu và backend vẫn kiểm tra độc lập. Form có label, lỗi dễ đọc, responsive. Client/types sinh từ OpenAPI được giữ trong frontend repo để typecheck phát hiện contract thay đổi.

## 11. Kiểm thử và đo tải

Các test và phép đo đã được thực hiện; danh sách tiêu chí dưới đây được đối chiếu với [VERIFICATION.md](VERIFICATION.md), không coi mọi tiêu chí mở rộng là đã có test tự động riêng.

| Mức | Kiểm tra | Điều cần chứng minh |
| --- | --- | --- |
| P0 | Capacity 1, A/B/C signup | A confirmed, B/C chờ vị trí 1/2 |
| P0 | Hủy A | B được đôn, C còn vị trí 1 |
| P0 | Hủy người chờ hoặc retry cancel | Không promotion thừa |
| P0 | Hai request hủy cùng confirmed | Chỉ đôn một người |
| P0 | Nhiều request tranh ghế cuối | Không overbooking hoặc active email trùng |
| P0 | Signup song song với cancel | Người đã chờ không bị vượt hàng |
| P0 | Giữ khóa event A, ghi event B từ connection khác | B commit được mà không chờ khóa event A |
| P0 | Hai API instance dùng chung PostgreSQL | Bất biến đúng, không dựa vào khóa RAM |
| P0 | Email trim/lowercase, hủy và đăng ký lại | Retry đúng bản ghi, rejoin mất ưu tiên cũ |
| P0 | Lỗi khi promotion | Cancellation cũng rollback |
| P0 | Phiên khác cố hủy | Không đổi DB hoặc rò rỉ dữ liệu riêng |
| P1 | Chờ khóa vượt giờ bắt đầu hoặc lock timeout | Đúng lỗi, không cấp ghế trái quy tắc |
| P1 | Đọc khi cancel/promotion | Snapshot nhất quán |

Integration tests dùng Testcontainers PostgreSQL cùng major triển khai, DB riêng từng suite. Không dùng EF InMemory để chứng minh locking. Tác vụ cạnh tranh dùng DbContext/connection riêng và barrier tạo tranh chấp thực sự.

k6 tách hai workload: nhiều event song song và một event nóng. Tăng dần tải, ví dụ 20 rồi 100 client, mỗi mức 60 giây trên môi trường ghi rõ cấu hình. Email/phiên phải phù hợp để không chỉ đo lỗi đăng ký trùng. Ghi nhận quy mô dữ liệu và chọn giờ event đủ xa để phép đo không vô tình biến thành lỗi EVENT_STARTED.

Ghi throughput, p50/p95/p99, 5xx/timeout, 409 nghiệp vụ riêng, CPU/RAM, pool wait, lock wait và thời gian transaction. Kiểm tra bất biến DB sau mỗi lượt; đo cả nhiều replica với tổng pool budget hợp lý. Số liệu đã đo được ghi trong VERIFICATION.md và không đại diện tải tối đa. Một event nóng vẫn tuần tự hóa phần cấp ghế; tăng API replica không tự loại điểm tranh chấp này.

## 12. Triển khai và mở rộng

Lấy source hai repo cùng cấp, từ backend repo chạy:

```sh
docker compose up --build
```

Compose ở backend repo build API từ `.` và frontend từ `../moviq-testing-frontend`. README phải ghi rõ prerequisite clone cả hai và revision tương thích. Một lệnh áp dụng sau khi lấy source; Compose đã được build/chạy trên môi trường cục bộ.

- PostgreSQL có healthcheck/named volume, mặc định chỉ ở private network. Connection string qua môi trường, không commit password.
- CLI job `dotnet Seats.Api.dll --setup` chạy migration/seed trước API, không để mọi replica tự migrate cạnh tranh. Không chạy lại DDL tham chiếu mỗi startup.
- Seed idempotent có marker/ID event cố định: một event còn chỗ, một event đầy có hàng chờ, ngày tương lai tại lần khởi tạo. Không ghi đè dữ liệu khi restart. Tạo registration seed theo cùng giao thức khóa/cấp ID của service.
- Frontend publish 3000, API nội bộ 8080, PostgreSQL nội bộ 5432. Proxy giữ cookie/header cần thiết; `APP_ORIGIN` thống nhất với public URL.
- Pool Npgsql giới hạn theo instance. `replica_count * MaxPoolSize` cộng migration/monitoring phải chừa headroom dưới `max_connections`; theo dõi pool wait trước khi tăng replica.
- API không giữ business state trong RAM; có thể thêm replica sau load balancer và cấu hình định tuyến frontend proxy tương ứng.
- Query ngắn, DTO projection/AsNoTracking phù hợp, tránh N+1 hoặc tải toàn bảng để đếm. Index trước, đo rồi mới thêm cache/PgBouncer/hàng đợi.
- Structured logs không PII, trace ID, readiness/liveness, metrics DB/transaction.

Khả năng chịu tải đến từ API async, pool có giới hạn, khóa đúng phạm vi, index và transaction ngắn. .NET/PostgreSQL tạo nền tảng để mở rộng; kết quả thực tế phải được xác nhận bằng workload cụ thể.

## 13. Kế hoạch và checklist

Ngân sách 3 giờ cần tính cả thời gian liên quan đã dùng để đọc/thiết kế. Thứ tự ưu tiên: skeleton/migration/Compose -> service và tests P0 -> UI/tích hợp -> seed/build/smoke -> README/AI notes và đo tải trong thời gian còn lại. Chưa ghi đây là thời gian thực tế.

- [x] Code hai repo, commit phản ánh công việc thực tế.
- [x] Một lệnh chạy sau khi clone hai repo cùng cấp, seed và persistence qua restart.
- [x] 13 test backend và 3 test trình duyệt đã đạt; xem phạm vi thực tế trong VERIFICATION.md.
- [x] Build backend/frontend, smoke proxy/cookie bằng hai browser context.
- [x] README ghi setup, giả định, trade-off, phần chưa làm, thời gian thực tế.
- [x] AI notes có 2-3 lần thực sự bác bỏ/chỉnh sửa AI, không dựng tình huống.
- [x] Part 1 giữ nguyên nội dung người dùng cung cấp.
- [x] Hai GitHub repository đã ghi nhận.
- [ ] Bổ sung portfolio/dự án đã vận hành và vai trò nếu ứng viên muốn đưa thêm.
- [x] Báo cáo đo tải có môi trường/workload/kết quả/giới hạn; chưa kịp đo thì nói rõ.

Source đã có trong `Coding/moviq-testing-backend` và `Coding/moviq-testing-frontend`. Bộ tài liệu ở `Coding/moviq-seats` được đồng bộ để tham chiếu. Source được bàn giao qua hai repository GitHub đã liên kết; hướng dẫn nộp bài ở SUBMISSION.md.

## 14. Ghi nhận khi triển khai

- Migration dùng CLI mode của chính API trong một Compose job, thay cho EF bundle riêng; vẫn bảo đảm API chỉ sẵn sàng sau migration.
- Frontend dùng CSS tokens/global CSS và Playwright, không cần CSS Modules/Vitest cho phạm vi nhỏ này.
- Phiên được cấp khi tải dữ liệu event để browser thường đã có cookie trước signup.
- Lỗi kết nối DB tạm thời bị EF bọc được trả 503; frontend chỉ tự thử lại GET, không tự phát lại POST.
- URL cục bộ cố định là 127.0.0.1 để không đụng tiến trình khác đang giữ localhost IPv6.
- Database/API có cổng loopback phục vụ phát triển; giao tiếp giữa container vẫn dùng private network.
- Histograms Meter đã có, exporter/pool-wait dashboard chưa triển khai; benchmark hiện đo latency HTTP và kiểm tra bất biến DB.
