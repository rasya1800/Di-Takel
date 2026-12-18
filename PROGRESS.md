# PROGRESS | DiTakel

## Status saat ini

Foundation F0 sudah dibuat pada workspace lokal; **gate tetap HOLD** untuk review bersama. Tidak ada fitur transaksi F1. Folder belum merupakan Git repository (`git status` menghasilkan fatal: not a git repository); belum ada branch/commit/push. Tidak ada SQL yang dieksekusi.

| Task | Status | Hasil / blocker |
|---|---|---|
| T00 | IMPLEMENTED | Solution .NET 10 dan monorepo `src/`, project backend/frontend terpisah, workflow CI build/test ber-pin SHA. GitHub repo/branch process belum dibuat oleh owner. |
| T01 | IMPLEMENTED / DBA REVIEW PENDING | Contracts DTO, entity/mapping EF Core, canonical state machine, SQL 001–005 dan rollback policy. DBA belum ditunjuk/review; skrip tidak dijalankan. |
| T02 | IMPLEMENTED | Loopback HTTPS/Host guard, BFF key, body/concurrency/OTP outer limits, CSP/headers, antiforgery global MVC, typed client fixed HTTPS. Local certificate trust belum diuji. |
| T03 | CODED / RUNTIME NOT VERIFIED | OTP HMAC/CSPRNG, browser binding, persistent serializable rate events, one-time consume, hashed bearer/session TTL, API role lookup, Web memory vault/logout. Perlu SQL Server, secrets lokal, dan security integration tests. |
| T04 | PARTIAL / TESTS BLOCKED | API fallback deny-by-default, role policies, `ICurrentActor` dealer scope primitive. Negative auth/ownership tests belum dapat dijalankan; business routes sengaja belum didaftarkan (404). |
| T05a | IMPLEMENTED | Login/logout dan role shell; menu bisnis berstatus “Belum tersedia”, tidak ada fake data. |
| T11 | BLOCKED / NOT RUN | Scanner khusus Semgrep/CodeQL dan secret scanner Gitleaks tidak tersedia; rules belum tersedia/ditinjau. .NET analyzer build dan SCA dicatat terpisah di `security/06-SAST-PLAN-REPORT.md`. |
| F0 Gate | HOLD | Persetujuan BRD/API/DB, DBA review/isolated DB, OTP/security tests, SAST triage, dan review manusia masih diperlukan. |

## Verifikasi aktual

| UTC | Command | Exit / hasil | Bukti dan batas |
|---|---|---|---|
| 2026-12-18 03:18 UTC | `dotnet build src/DiTakel.sln --configuration Release --no-restore` | 0; 0 warning, 0 error | Build solution lokal; SDK 10.0.101. |
| 2026-12-18 03:18 UTC | `dotnet test src/DiTakel.sln --configuration Release --no-build --no-restore` | 0; 15 passed, 0 failed, 0 skipped | Contract/OpenAPI fixtures, state-machine, dan EF model mapping; bukan integration/security tests SQL. |
| 2026-12-18 03:18 UTC | `dotnet restore src/DiTakel.sln --locked-mode` | 0 | Lock files berhasil digunakan. |
| 2026-12-18 03:18 UTC | `dotnet list src/DiTakel.sln package --vulnerable --include-transitive` | 0; tidak melaporkan vulnerable packages | SCA NuGet saja, bukan SAST/secret scan. |
| 2026-12-18 03:21 UTC | Static hash/DDL review SQL 001, 002, 003, 005 | 0; 4 SHA-256 script hashes cocok, tidak ada `DROP`/`TRUNCATE` | Pemeriksaan berkas saja; sintaks/constraint tetap menunggu DBA/SQL Server. |
| 2026-12-18 03:18 UTC | dedicated SAST/secret scan | NOT RUN | `semgrep`, `codeql`, `gitleaks` tidak tersedia di environment. Jangan tafsirkan sebagai zero findings. |
| 2026-12-18 03:18 UTC | SQL runtime verification / `sqlcmd` | NOT RUN | `sqlcmd` tersedia, tetapi tidak ada DB latihan/izin DBA; tidak ada koneksi atau eksekusi skrip. |

## Review dan keputusan yang masih diperlukan

- Business scope/UAT: Nanang; API/FE-BE contract: Andry, Dicky, Farrel; OTP/security: Agung; environment/Git/DB: Surya; SQL: DBA yang ditunjuk — seluruh approval masih mengikuti status PENDING pada BRD.
- Catat review/approval F0 oleh manusia di sini sebelum anggota mulai F1. Sesudah F0 diterima, Andry melanjutkan T05/T06/T09 dealer; Farrel T08/T09 warehouse; gunakan branch dari `develop` yang sudah disetujui.
- Baseline source belum mempunyai commit SHA karena repo Git belum disiapkan. Tidak ada bukti SAST, OTP SQL, certificate, atau authorization integration yang dibuat-buat.

## Sesi T08 warehouse (Farrel), branch lokal `feature/warehouse-fulfillment-tracking`

**Catatan gate:** F0 masih HOLD dan `develop` belum ada. Farrel memutuskan mulai lebih dulu secara lokal dari `main` (4b983a7) hanya untuk inti yang disepakati spesifikasi modul Farrel (dok. 07) dan dokumen repo. Belum di-push/merge; perlu rebase ke `develop` setelah F0 diterima.

| Task | Status | Hasil / blocker |
|---|---|---|
| T08 API | CODED / UNIT TESTED / SQL NOT RUN | `Api/Modules/Fulfillment/WarehouseController.cs`: 6 operasi kontrak (WarehouseQueue, WarehouseShipments, WarehouseOrderDetail, WarehousePack, WarehouseShip, WarehouseDeliver). Policy `Warehouse`, scope READY_FOR_FULFILLMENT..DELIVERED, di luar scope = 404, rowversion 409 `STALE_VERSION`, transisi 409 `INVALID_TRANSITION`, resi 400/409 `DUPLICATE_TRACKING`. Status + shipment + history + audit dalam satu transaksi; percobaan yang ditolak diaudit `DENIED` setelah rollback. |
| T08 tracking projection | CODED | `ITrackingProjection` (Application/Modules/Tracking) untuk dipakai DealerTracking milik Andry; tanpa user id/phone. |
| T08 Web | CODED / RUNTIME NOT VERIFIED | `Web/Areas/Warehouse`: Antrean Fulfillment, Status Pengiriman, detail + form Kemas/Kirim/Selesai (antiforgery, PRG 303, reload dari server saat 409). |
| T09 warehouse | PARTIAL | `IWarehouseOrders.DashboardAsync` (hitungan per status gudang + 10 terbaru, scope sama). Belum disambungkan ke `GET /dashboard` karena endpoint bersama semua role. |
| SQL 006 | DRAFT / DBA REVIEW PENDING | `database/006_warehouse_delivery_grant.sql`: `GRANT UPDATE (DeliveredByUserId, DeliveredUtc) ON logistics.Shipments`. Tanpa ini Deliver gagal di runtime (005 hanya SELECT, INSERT). Hash dihitung dengan aturan README (LF). **Tidak dijalankan.** |

### Verifikasi aktual (sesi ini)

| UTC | Command | Exit / hasil | Bukti dan batas |
|---|---|---|---|
| 2026-12-18, sebelum perubahan | baseline `dotnet build` + `dotnet test` di `main` | 0; 0 warning; 15 passed | SDK 10.0.402. |
| 2026-12-18 03:55 UTC | `dotnet build src/DiTakel.sln --configuration Release --no-restore` | 0; 0 warning, 0 error | Termasuk Razor views area Warehouse. |
| 2026-12-18 03:55 UTC | `dotnet test src/DiTakel.sln --configuration Release --no-build` | 0; ContractTests 15 passed; UnitTests 83 passed, 0 failed | UnitTests memakai EF Core InMemory: **tidak** membuktikan atomisitas SQL (ST-25), unique index resi (ST-24) atau konkurensi nyata (ST-21/UAT-10). |
| 2026-12-18 03:55 UTC | `dotnet restore src/DiTakel.sln --locked-mode` | 0 | Lock file baru untuk `tests/DiTakel.UnitTests`. |
| 2026-12-18 03:55 UTC | `dotnet list src/DiTakel.sln package --vulnerable --include-transitive` | 0; tidak ada vulnerable packages | SCA saja. |
| 2026-12-18 03:55 UTC | Integration test SQL Server, runtime Web+API, UAT-06/07/10 | NOT RUN / BLOCKED | Belum ada DB latihan terisolasi yang disetujui dan DBA; login OTP butuh DB. |

### Perubahan file bersama (perlu review pemilik)

- `src/DiTakel.Api/Program.cs`: satu baris `AddFulfillmentModule()`.
- `src/DiTakel.Web/Views/Shared/_Layout.cshtml`: menu gudang jadi link, `RenderSectionAsync("Styles")`, `asp-area=""` pada link Home/Auth agar benar dari halaman Area.
- `src/DiTakel.sln`: tambah `tests/DiTakel.UnitTests`.
- `Web/Areas/Warehouse/Clients/WarehouseApi.cs` sementara: client bersama `DiTakelApiClient` mengembalikan null untuk semua error sehingga UI tidak bisa membedakan 404/409. Hapus setelah client bersama (Dicky) mengembalikan status + Problem code.

### Sengaja belum dibangun (menunggu keputusan tim; lihat konflik C1–C18 spesifikasi 07)

Format resi spesifikasi 07 (8–20 tanpa `SIM-`), kurir, tanggal kirim/terima yang diinput, nama penerima, status `CONFIRMED`, jalur cancel, kartu "selesai hari ini", kolom dealer/jumlah item di antrean, urutan antrean terlama dulu, pencarian berdasarkan resi. Ditandai `TODO(spec-07 Cx)` di kode.

### Sesi T08 lanjutan: desain mengikuti prototipe tim (Prototipe DealerTrack.html)

- `Web/Areas/Warehouse/Views/Shared/_WarehouseLayout.cshtml` (baru): top bar + sidebar gelap seperti prototipe, item menu aktif. Layout bersama `_Layout.cshtml` tidak dipakai di halaman gudang. **Perlu review Andry.**
- `wwwroot/css/warehouse.css`: CSS prototipe disalin; style inline prototipe diganti class (CSP `style-src 'self'`). Dialog Kemas/Kirim/Selesai memakai `:target` tanpa JavaScript. `wwwroot/js/warehouse.js`: klik baris tabel membuka order (lokal, CSP-safe).
- `Api/Modules/Dashboard/DashboardController.cs` (baru, endpoint bersama `GET /dashboard`): WAREHOUSE memakai `IWarehouseOrders.DashboardAsync`; role lain 501 `NOT_IMPLEMENTED` sampai Andry/Dicky menambahkan bagiannya. **Perlu review tim.**
- Halaman baru `/warehouse/dashboard` (kartu KPI seperti prototipe; "Diterima hari ini" diganti "Diterima" total, TODO C7).
- Font Inter/Space Grotesk: `@font-face` merujuk `wwwroot/fonts/*.woff2`, berkas belum ada (unduhan menunggu izin Farrel); sementara fallback system-ui.
- Build 0 warning, test 15 + 83 passed (2026-12-18).

### Pemeriksaan keamanan tanpa DB (2026-12-18)

| Command | Hasil | Batas |
|---|---|---|
| Uji manual pada preview gudang (Web asli + API palsu): CSRF, overposting, double submit, resi, XSS, input gaya SQLi, id tidak dikenal, bypass role | 34 pass, 0 fail | API palsu: policy role API dan SQL tidak teruji. Bukti di `workshop/security-evidence` milik Farrel (di luar repo) |
| `dotnet test` | ContractTests 15 passed; UnitTests 91 passed | + JSON ketat menolak field tambahan; pencarian dikirim sebagai parameter SQL (`ToQueryString`, tanpa koneksi) |
| `dotnet build -p:AnalysisLevel=latest-all` (SAST bawaan .NET) | awal 187 warning, rescan 174; tidak ada aturan keamanan (CA2100/CA3xxx/CA5xxx) | CA1062/CA1307 di kode gudang diperbaiki; CA2007/CA1515 tidak berlaku. Semgrep/CodeQL/Gitleaks belum dijalankan (T11) |

### Uji dengan SQL Server lokal sekali pakai (disetujui Farrel, 2026-12-18)

DB: LocalDB `(localdb)\MSSQLLocalDB`, database `DiTakel_Training` milik laptop Farrel; login runtime `ditakel_runtime` (bukan dbo). Secret hanya di env var lokal, tidak di git.

| Command | Exit / hasil | Bukti dan batas |
|---|---|---|
| `sqlcmd -b -I -i database/001..006` | 0; 004 = READY (11 tabel, 6 akun, 6 produk) | Tanpa `-I`, 002 gagal (`QUOTED_IDENTIFIER`); skrip tim tidak diubah. 006 masih draft untuk DBA. Order uji dimasukkan lewat fixture lokal (T07 belum ada) |
| API asli + `api_checks.py` (di luar repo) | 44 passed, 0 failed | Role 403/401, scope 404, alur pack→ship→deliver, history/audit, rowversion 409, resi duplikat 409, 4 pack paralel → satu sukses, rollback saat insert audit ditolak, deliver gagal tanpa grant 006 |
| Uji izin login runtime | UPDATE/DELETE history & audit ditolak; ubah TrackingNo ditolak; DROP ditolak | Least privilege sesuai 005 + 006 |
| **BUG T03 (Dicky)** | `POST /auth/otp/request` dan `/otp/verify` → 500 | `InvalidOperationException`: atribut validasi `[property: ...]` pada record `OtpRequest`/`OtpVerify`. Perbaikan: hapus target `property:`. Sudah diuji lokal lalu di-revert; tidak di-commit. `CreateOrder` (Andry) memakai pola yang sama |
| Web + API di browser | NOT RUN | Sertifikat dev belum dipercaya di laptop; butuh `dotnet dev-certs https --trust` oleh pemilik laptop |

### Spesifikasi modul 07 dipenuhi (Farrel, 2026-12-18)

Atas arahan Farrel, dokumen 07 menjadi acuan modul gudang bila berbeda dari repo. Dibangun: resi 8–20 huruf kapital/angka; tanggal kirim & terima diinput (tidak di masa depan; terima ≥ kirim) dengan waktu pencatatan + pelaku tetap dicatat sistem (`database/008` draft); kurir wajib + nama penerima (`007`); kolom antrean/pengiriman sesuai 2.2/2.4; filter status di antrean; kartu "Diterima hari ini"; daftar aktif = SHIPPED; pesan MSG-42/50–53/60/61.

| Command | Hasil | Batas |
|---|---|---|
| `dotnet test` | ContractTests 15, UnitTests 120 passed | |
| FT-F-01..12 via API asli + LocalDB (001–008) | **12/12 Pass** | Tampilan pesan MSG di Web diuji unit test, belum lewat browser (sertifikat dev belum dipercaya). Login T03 rusak, sesi uji dibuat langsung di DB |
| Belum di modul ini | "Catatan" order dealer | Tidak ada kolom di `sales.Orders`; milik modul buat order dealer (Andry, T06) |
