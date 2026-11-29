# SecureVault | Enterprise SFTP Web Portal

**Bản MVP / starter kit để pilot nội bộ. Không phải hệ thống production đã kiểm định.**

## 1. Trải nghiệm website ngay

Mở `preview.html` bằng Chrome hoặc Edge (không cần cài đặt, không cần Internet). Dùng các nút chọn tài khoản và mật khẩu mẫu `Demo@123456`:

| Tài khoản mô phỏng | Vai trò | Quyền |
|---|---|---|
| admin@demo.local | Admin | Tất cả tệp, tài khoản, lịch sử |
| member@demo.local | Member | Tệp của mình, lịch sử của mình |
| auditor@demo.local | Auditor | Lịch sử toàn hệ thống, không đọc nội dung tệp |

Bản offline dùng dữ liệu giả trong bộ nhớ JavaScript, hoàn toàn không kết nối SFTP hoặc SQL Server, xác thực chỉ mô phỏng. Tệp thử nghiệm và thay đổi bị mất khi tải lại. Không nhập thông tin hoặc tệp doanh nghiệp thật. React UMD 16 được nhúng chỉ để mở file offline; ứng dụng triển khai thật dùng React 19 và không nhập module demo.

## 2. Kiến trúc

Modular Monolith: một ứng dụng ASP.NET Core Web API 10 LTS phục vụ cả tài nguyên React SPA và API trên cùng origin. Hai hạ tầng phụ trợ là SQL Server và OpenSSH SFTP, không phải microservices nghiệp vụ. Browser không trực tiếp truy cập cổng SFTP hoặc database.

```mermaid
flowchart LR
  U[Nhân viên / quản trị / kiểm soát] -->|HTTPS 443| P[Reverse proxy / TLS - production]
  P --> W[ASP.NET Core 10 + React SPA]
  subgraph M[Modular Monolith - một tiến trình API]
    W --> A[Auth & RBAC]
    W --> F[File Management]
    W --> H[Dashboard & Audit]
    W --> B[User Administration]
  end
  A --> D[(SQL Server - user / metadata / audit)]
  B --> D
  H --> D
  F --> D
  F -->|SSH.NET / SFTP 22 / SSH key| S[(OpenSSH - nội dung tệp)]
```

Pilot Docker chỉ bind HTTP 127.0.0.1:8080, không có TLS proxy; production bắt buộc có proxy HTTPS và chuyển cấu hình từ `LocalDemo` sang `Production`. SQL và SFTP không publish cổng ra host trong compose.

| Thành phần | Vai trò |
|---|---|
| React 19 / Vite | Login, dashboard, file management, user admin, audit, responsive UI |
| ASP.NET Core | Kiểm tra session, quyền, CSRF; điều phối giao dịch tệp và SQL |
| EF Core 10 + SQL Server | Mô hình dữ liệu, truy vấn có tham số, metadata và audit |
| SSH.NET | SSH public-key authentication; đối chiếu fingerprint SHA256 đã cấu hình; SFTP upload/download/delete |
| OpenSSH | Chroot, internal-sftp, không shell, không mật khẩu, không forwarding |

## 3. Database

```mermaid
erDiagram
  USERS ||--o{ FILES : owns
  USERS o|--o{ AUDIT_EVENTS : performs
  FILES o|--o{ AUDIT_EVENTS : concerns
  USERS {
    uniqueidentifier Id PK
    nvarchar Email
    nvarchar NormalizedEmail UK
    nvarchar DisplayName
    nvarchar PasswordHash
    nvarchar Role
    bit Active
    bit MustChangePassword
    uniqueidentifier SecurityStamp
    datetimeoffset CreatedAt
    rowversion Version
  }
  FILES {
    uniqueidentifier Id PK
    uniqueidentifier OwnerId FK
    nvarchar Name
    nvarchar RemotePath UK
    nvarchar Sha256
    bigint SizeBytes
    nvarchar State
    datetimeoffset CreatedAt
    datetimeoffset UpdatedAt
    rowversion Version
  }
  AUDIT_EVENTS {
    bigint Id PK
    uniqueidentifier ActorId FK
    uniqueidentifier FileId FK
    nvarchar ActorName
    nvarchar Action
    nvarchar Target
    bit Success
    nvarchar Detail
    nvarchar Ip
    datetimeoffset CreatedAt
  }
```

`ActorId` và `FileId` có thể NULL (ví dụ login thất bại hoặc sự kiện không liên quan tệp). Roles là 3 giá trị cố định trong Users, chưa cần bảng many-to-many; phù hợp scope MVP. Dùng SQL Server lưu metadata, không lưu nội dung tệp (BLOB). `RemotePath` do server sinh từ GUID, không cho người dùng cung cấp đường dẫn. `Sha256` xác minh tính toàn vẹn khi tải xuống. `Version` là rowversion hỗ trợ kiểm soát cập nhật đồng thời. Index email chuẩn hóa duy nhất, RemotePath duy nhất, OwnerId/State/UpdatedAt, ActorId/CreatedAt và CreatedAt cho audit.

Schema chính thức trong `backend/Domain/Models.cs` và `backend/Infrastructure/VaultDb.cs`. `docs/schema-reference.sql` là DDL tham khảo để review; compose dùng EF EnsureCreated trên DB trống, KHÔNG chạy đồng thời DDL tham khảo với cơ chế này. Production phải dùng migration đã review.

### Trạng thái file và tính nhất quán

Upload: `Pending` → tạo tệp `.part` qua SFTP → rename sang `.bin` → `Ready` + audit trong cùng SQL SaveChanges. Khi SFTP lỗi: `Failed` + audit lỗi. Nếu SQL không cập nhật được sau khi SFTP thành công, bản ghi vẫn Pending và tệp có thể đã tồn tại; cần đối soát (không có distributed transaction).

Download: chỉ đọc tệp `Ready` được phép truy cập, kiểm tra kích thước và SHA256, ghi audit `RESPONSE_PREPARED` rồi mới gửi HTTP attachment. Audit thành công không bảo đảm trình duyệt nhận đủ byte. Tệp tạm được xóa khi stream dispose; cần encrypted temp volume trong production.

Delete: `Ready` → `Deleting` (atomic SQL update) → SFTP delete → `Deleted` + audit. Khi lỗi: `DeleteFailed`; các trạng thái chưa hoàn tất không xuất hiện trong danh sách tệp Ready. Cần job reconciliation trong production, bản này không tự xóa tệp không xác định. Rename thay đổi tên hiển thị trong SQL, không di chuyển đường dẫn vật lý SFTP. Không cho thay phần mở rộng.

## 4. Chạy full stack trên máy Windows / Linux

**Điều kiện:** Docker Desktop với Linux containers và Docker Compose v2, Windows khuyến nghị WSL2 (Ubuntu), OpenSSH client và OpenSSL. Docker host x86-64 phù hợp SQL Server Linux image, dành ít nhất 4-6 GB RAM cho pilot. Cần Internet để tải images và NuGet/npm lần đầu. Không cần cài .NET hoặc Node trực tiếp nếu dùng Docker. SQL Server Developer edition chỉ dùng phát triển/kiểm thử, không dùng production.

Trong WSL/Linux, giải nén thư mục dự án vào thư mục home (ví dụ `~/SecureVault`, không nên dùng `/mnt/c` do quyền private key). Chạy với tài khoản thường có quyền Docker:

```bash
cd ~/SecureVault
bash deploy/init-local.sh
docker compose up --build -d
docker compose ps
docker compose logs --tail=100 api db-init sftp
```

Script tạo `.env`, cặp SSH keys của API và SFTP host, fingerprint SHA256 và thư mục Data Protection. Không ghi đè secrets hiện có. `.env` có `ADMIN_EMAIL` và `ADMIN_PASSWORD` ngẫu nhiên; mở bằng editor an toàn, không chia sẻ. Tài khoản đầu tiên phải đổi mật khẩu. Không sử dụng tài khoản demo offline cho môi trường thật.

Mở **http://localhost:8080**. `/api/health` trả trạng thái kết nối database, không phải kiểm tra SFTP. Thử upload một file TXT mẫu, download và so SHA256. Tạo thêm Member và Auditor, xác minh giới hạn quyền. Docker giữ dữ liệu bằng named volumes `sql-data` và `sftp-data`.

```bash
docker compose stop        # dừng, giữ dữ liệu
docker compose up -d       # chạy lại
docker compose down        # xóa containers, giữ named volumes
```

KHÔNG chạy `docker compose down -v` nếu muốn giữ dữ liệu. Không xóa `.runtime` hoặc `.env` của môi trường đang chạy; việc tạo keys/credentials mới không tự cập nhật SQL cũ và host pin. Backup dữ liệu, secrets và SSH host keys có kiểm soát.

### Sử dụng SFTP có sẵn

Thay `Sftp__Host`, `Sftp__Port`, `Sftp__User`, `Sftp__PrivateKeyPath`, `Sftp__HostKeySha256` và kết nối SQL bằng cấu hình môi trường phù hợp; bỏ container SFTP cục bộ nếu dùng dịch vụ có sẵn. Tạo tài khoản service SFTP riêng với đường dẫn `/files` trong chroot, quyền ghi/đọc/xóa đúng thư mục. Lấy host fingerprint từ quản trị viên qua kênh đáng tin cậy, không tự tin cậy key bất kỳ. Không đưa private key vào source hoặc frontend.

### Cấu trúc mã nguồn

```
SecureVault/
├── preview.html                  # offline demo, không dùng production
├── frontend/
│   ├── index.html
│   ├── package.json
│   ├── vite.config.js
│   └── src/
│       ├── main.js               # entry point React thật
│       ├── app.js                # UI, screens, role-aware navigation
│       ├── api.js                # HTTP / CSRF / browser download
│       ├── demo-api.js           # offline mock, không import production
│       └── styles.css
├── backend/
│   ├── SecureVault.Api.csproj
│   ├── Program.cs                # DI, middleware, auth policies, routing
│   ├── appsettings.json
│   ├── Domain/Models.cs
│   ├── Features/
│   │   ├── Auth.cs
│   │   ├── Files.cs
│   │   ├── Administration.cs    # users, dashboard, audit
│   │   └── Common.cs
│   └── Infrastructure/
│       ├── VaultDb.cs
│       └── SftpStorage.cs
├── deploy/
│   ├── init-local.sh
│   ├── db-init.sh / db-init.sql
│   ├── build-preview.py
│   └── sftp/                    # Dockerfile, sshd_config, entrypoint
├── docs/                        # schema và acceptance checklist
├── tests/test_preview.py         # browser smoke test offline
├── Dockerfile                    # build React + publish .NET
└── compose.yaml
```

### API

| Method / route | Mục đích | Quyền |
|---|---|---|
| GET /api/auth/csrf | Cấp token chống CSRF | Public |
| POST /api/auth/login | Đăng nhập, cookie HttpOnly, audit | Public + CSRF |
| GET /api/auth/me | Profile của phiên hiện tại | Authenticated |
| POST /api/auth/password | Đổi mật khẩu, đổi security stamp | Authenticated |
| POST /api/auth/logout | Xóa cookie, thu hồi các phiên cũ qua security stamp | Authenticated |
| GET /api/dashboard | KPI theo phạm vi quyền | Admin/Member/Auditor |
| GET /api/files | 1.000 tệp Ready gần nhất | Admin/Member |
| POST /api/files | Upload multipart `file` | Admin/Member |
| GET /api/files/{id}/download | SFTP download + kiểm SHA256 | Admin/Owner |
| PATCH /api/files/{id} | Đổi tên | Admin/Owner |
| DELETE /api/files/{id} | Xóa nội dung SFTP, giữ metadata/audit | Admin/Owner |
| GET /api/history | 200 giao dịch gần nhất | Admin/Auditor; Member chỉ của mình |
| GET /api/users | Danh sách 1.000 tài khoản | Admin |
| POST /api/users | Tạo tài khoản và mật khẩu tạm | Admin |
| PATCH /api/users/{id} | Đổi role/khóa tài khoản, thu hồi session | Admin, không sửa chính mình |
| GET /api/health | SQL connectivity | Public (giới hạn mạng nội bộ) |

API mutation yêu cầu header `X-CSRF-TOKEN` lấy từ `/api/auth/csrf`. Token refresh sau login/đổi mật khẩu. Cookie không lưu token trong localStorage. Mật khẩu hash bằng ASP.NET Core PasswordHasher PBKDF2 (210.000 iterations theo cấu hình mẫu), bắt buộc đổi khi tạo mới. Phiên 8 giờ không sliding, stamp và trạng thái được kiểm tra qua SQL mỗi request. Khi khóa/đổi vai trò/đổi mật khẩu/logout, các session hiện tại bị vô hiệu ở request tiếp theo. Đăng nhập và đổi mật khẩu rate-limit 10 request/phút/IP; rate-limit toàn cục 240 request/phút/IP. Trong production phải cấu hình IP thực qua trusted proxy và rate-limit theo tài khoản ở edge.

## 5. Lộ trình từng giai đoạn

1. **Foundation**: chạy local Docker, kiểm tra cấu hình mạng, xác minh host key, schema, backup/restore. Chốt phạm vi Admin/Member/Auditor với IT và nghiệp vụ.
2. **Authentication/RBAC**: kiểm tra tạo tài khoản, bắt buộc đổi mật khẩu, khóa tài khoản, negative tests API không dựa vào ẩn nút giao diện. Chọn SSO/MFA cho production.
3. **File transfer**: kiểm thử file TXT/PDF/Office, kích thước 50 MiB, SHA256, SFTP gián đoạn, sai host key, DB gián đoạn, race giữa rename/delete; chốt loại tệp và quota. Tích hợp malware scanning/quarantine trước khi Ready.
4. **Dashboard/audit**: nghiệm thu KPI, filter, export và lưu giữ log; bổ sung server-side pagination, audit bất biến tập trung, cảnh báo lỗi và job reconciliation.
5. **Production hardening**: proxy TLS, chứng chỉ SQL tin cậy, least privilege, migration identity riêng, khóa bảo vệ Data Protection, secrets manager, encrypted disks/temp/backups, SIEM, giám sát, kiểm thử tải và pentest. Không dùng compose local làm production nguyên trạng.

## 6. Quyết định và giới hạn hiện tại

- Quyền tệp mặc định theo owner hoặc admin toàn hệ thống, Auditor chỉ audit. Chưa có quyền nhóm/phòng ban, chia sẻ tệp, thư mục logic, SSO/MFA, reset mật khẩu do IT hoặc soft-delete/restore nội dung.
- Giới hạn 50 MiB mỗi tệp; extension allowlist không bảo đảm an toàn nội dung. Chưa có malware scanner, MIME/magic validation, DLP hay quarantine; không sử dụng với dữ liệu thật trước khi bổ sung các kiểm soát này.
- Có SHA256 và pin host key, bảo mật dữ liệu khi truyền; mã hóa dữ liệu ở trạng thái lưu trữ cần được cấu hình trên storage/DB/temporary volume và backup. Data Protection key file cần mã hóa/bảo vệ ở production.
- Audit là append-only từ API UI, chưa bất biến trước DBA hoặc xâm nhập DB; chỉ một số lỗi được ghi (login, file upload/download/delete, đổi mật khẩu); chưa đầy đủ denied-request audit, correlation ID hoặc log shipping.
- SFTP thao tác sync, giới hạn 4 thao tác cùng lúc theo tiến trình; chưa có job queue, resume/chunking, quota, giám sát dung lượng, pagination thực sự, distributed rate-limit hoặc retry/reconciliation tự động. Khi tải xuống, browser giữ tối đa một tệp 50 MiB trong bộ nhớ; giới hạn body 52 MiB.
- Pilot dùng `EnsureCreated` và `db_owner` cho app DB user để tạo schema; production dùng EF migrations và DB runtime user chỉ có quyền CRUD cần thiết, audit insert/read tùy vai trò kỹ thuật. `TrustServerCertificate=True` chỉ trong pilot, production yêu cầu chứng chỉ hợp lệ với `TrustServerCertificate=False`.
- Dockerfile pin phiên bản package chính, chưa có npm lockfile/lock dependencies do registry không truy cập được trong môi trường tạo mã. Tạo lockfile, dùng `npm ci`, khóa image digest và quét CVE trước release.
- **Kiểm thử đã thực hiện:** browser demo bằng Chromium/Playwright: login, upload, rename, download byte-identical, delete, audit, create user, isolation Member, Auditor không có file/user menu, mobile login. Kiểm tra cú pháp JS, shell và parse YAML. **Chưa xác minh build .NET/Vite, chạy Docker, kết nối SFTP/SQL Server thực tế** vì môi trường tạo mã thiếu .NET/Docker và không truy cập npm registry. Thực hiện `docs/acceptance-tests.md` trước nghiệm thu; không coi source là bản production-ready.

## 7. Tài liệu tham khảo

- .NET support lifecycle: https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core
- ASP.NET Core CSRF: https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0
- SSH.NET: https://www.nuget.org/packages/SSH.NET/2026.0.1
- EF Core SQL Server: https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer/10.0.15
- SQL Server Linux Docker: https://learn.microsoft.com/sql/linux/quickstart-install-connect-docker
