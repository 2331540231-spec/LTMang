# Acceptance checklist — real full stack (not yet executed)

Use a throwaway pilot environment and synthetic files. Record evidence, result and owner for every test before production approval.

| ID | Test | Expected result |
|---|---|---|
| A01 | `docker compose up --build -d`; inspect logs and `ps` | All services healthy/running; db-init exit 0; frontend loads |
| A02 | `GET /api/health` | HTTP 200, database reachable |
| A03 | First admin login and attempt `/api/files` before password change | Forced change; API denies until new password |
| A04 | Repeated invalid login | No email enumeration in response; 401 then 429; audit failure |
| A05 | Mutation without CSRF header / invalid token | HTTP 400; no state change |
| A06 | Login Member A and Member B; upload different files | A lists own only, B lists own only; Admin sees both |
| A07 | Member B calls A's exact file ID for download, PATCH and DELETE | 404 or denied; no file change |
| A08 | Auditor invokes file API/user API directly | 403; history visible only per policy |
| A09 | Admin locks active member or changes role | Previously authenticated session rejected on subsequent request |
| A10 | Logout then replay old session cookie | Rejected; stamp revoked |
| A11 | Upload supported sample under 50 MiB | File Ready; remote GUID path; audit success; no BLOB in SQL |
| A12 | Download sample; compare SHA256 using `sha256sum` | Identical bytes; attachment; audit response prepared |
| A13 | Upload empty file, exe, traversal-like name, 51 MiB file | Rejected; no Ready row |
| A14 | Rename file and attempt extension change | Valid rename works; extension change blocked; remote key unchanged |
| A15 | Delete allowed file | File hidden; remote data absent; metadata Deleted; audit success |
| A16 | Stop SFTP then upload/download/delete | Failure recorded; no falsely reported Ready or Deleted |
| A17 | Replace fingerprint with wrong pin in disposable environment | Host rejected; no transfer |
| A18 | Tamper disposable remote file with different bytes | Download rejected via size/hash check; audit failure |
| A19 | Simulate SQL failure after SFTP commit | Pending/Deleting needs reconciliation; no falsely committed audit |
| A20 | Restart containers; test preserved data and access | Persistent SQL/SFTP volumes and host key; expected session behavior |
| A21 | Test concurrent admin changes and file rename/delete | No privilege escalation, no lost metadata update; failures handled |
| A22 | Review production TLS, database cert, DB least privilege, storage encryption, backup restore | All verified before go-live |
| A23 | Test malware scanner, quarantine and centralized immutable audit (not included) | Must be implemented and accepted before real data |
| A24 | Load test, temp disk capacity, storage quotas, timeout and reconcile stuck rows | Meets agreed SLA and security thresholds |

For API tests with cookie authentication, fetch `/api/auth/csrf`, keep cookie jar, send returned token as `X-CSRF-TOKEN` on mutations; fetch a fresh token after login/credential changes. Use browser devtools or an API test client. Never paste actual secrets into reports.

Offline automated smoke test: `python tests/test_preview.py` with playwright and Chromium available (`/usr/bin/chromium` in the creation environment; change executable_path to match your machine). The test loads embedded HTML into Chromium, not a real server. It does not establish production security or backend correctness.
