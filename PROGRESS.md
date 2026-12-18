# PROGRESS | DiTakel

## Status saat ini

Foundation F0 sudah dibuat; **gate tetap HOLD** untuk bukti DBA, security integration, dan signoff. Implementasi F1 awal sekarang ada di working tree untuk katalog/order, proses sales, fulfillment, dan MVC shell. SQL hanya disiapkan, tidak dieksekusi. Repo lokal adalah clone pada branch `main`; belum ada commit/push.

| Task | Status | Hasil / blocker |
|---|---|---|
| T00 | IMPLEMENTED | Solution .NET 9 dan monorepo `src/`, project backend/frontend terpisah, workflow CI build/test ber-pin SHA. GitHub repo/branch process belum dibuat oleh owner. |
| T01 | IMPLEMENTED / DBA REVIEW PENDING | Contracts DTO, entity/mapping EF Core, canonical state machine, SQL 001â€“005 dan rollback policy. DBA belum ditunjuk/review; skrip tidak dijalankan. |
| T02 | IMPLEMENTED | Loopback HTTPS/Host guard, BFF key, body/concurrency/OTP outer limits, CSP/headers, antiforgery global MVC, typed client fixed HTTPS. Local certificate trust belum diuji. |
| T03 | CODED / RUNTIME NOT VERIFIED | OTP HMAC/CSPRNG, browser binding, persistent serializable rate events, one-time consume, hashed bearer/session TTL, API role lookup, Web memory vault/logout. Perlu SQL Server, secrets lokal, dan security integration tests. |
| T04 | PARTIAL / TESTS BLOCKED | API fallback deny-by-default, role policies, `ICurrentActor` dealer scope primitive. Negative auth/ownership tests belum dapat dijalankan; business routes sengaja belum didaftarkan (404). |
| T05a | IMPLEMENTED | Login/logout dan role shell; menu bisnis berstatus â€œBelum tersediaâ€, tidak ada fake data. |
| T11 | BLOCKED / NOT RUN | Scanner khusus Semgrep/CodeQL dan secret scanner Gitleaks tidak tersedia; rules belum tersedia/ditinjau. .NET analyzer build dan SCA dicatat terpisah di `security/06-SAST-PLAN-REPORT.md`. |
| F0 Gate | HOLD | Persetujuan BRD/API/DB, DBA review/isolated DB, OTP/security tests, SAST triage, dan review manusia masih diperlukan. |
| F1 initial | PARTIAL / NOT UAT-READY | API operations controller dan MVC views untuk katalog/order/sales/gudang ditambahkan; perlu refactor service boundaries, runtime DB verification, negative authorization/concurrency tests, dan UAT. Contract OpenAPI belum punya route cancel; jangan implementasi route baru tanpa review contract. |

## Verifikasi aktual

| UTC | Command | Exit / hasil | Bukti dan batas |
|---|---|---|---|
| 2026-12-18 05:46 UTC | `dotnet restore src/DiTakel.sln --locked-mode` | 0 | SDK 9.0.312; seluruh project restored dari lock files. |
| 2026-12-18 05:46 UTC | `dotnet build src/DiTakel.sln --configuration Release --no-restore` | 0; 0 warning, 0 error | Build solution lokal setelah menghapus development stack-trace log. |
| 2026-12-18 05:46 UTC | `dotnet test src/DiTakel.sln --configuration Release --no-build --no-restore` | 0; 15 passed, 0 failed, 0 skipped | Contract/OpenAPI fixtures, state-machine, dan EF model mapping; bukan integration/security tests SQL. |
| 2026-12-18 03:18 UTC | `dotnet restore src/DiTakel.sln --locked-mode` | 0 | Lock files berhasil digunakan. |
| 2026-12-18 03:18 UTC | `dotnet list src/DiTakel.sln package --vulnerable --include-transitive` | 0; tidak melaporkan vulnerable packages | SCA NuGet saja, bukan SAST/secret scan. |
| 2026-12-18 03:21 UTC | Static hash/DDL review SQL 001, 002, 003, 005 | 0; 4 SHA-256 script hashes cocok, tidak ada `DROP`/`TRUNCATE` | Pemeriksaan berkas saja; sintaks/constraint tetap menunggu DBA/SQL Server. |
| 2026-12-18 05:47 UTC | `dotnet list src/DiTakel.sln package --vulnerable --include-transitive` | 0; tidak ada vulnerable package dilaporkan | SCA NuGet saja, bukan SAST/secret scan. |
| 2026-12-18 05:47 UTC | Local HTTP smoke: Web `/auth/login`, API `/health/live`, API `/health/ready` | Web 200; API live 200; API ready 503 | Database readiness gagal; probe read-only mengklasifikasikan TLS certificate trust. |
| 2026-12-18 05:47 UTC | `git diff --check` | 0 | Tidak ada whitespace error; Git hanya memberi peringatan normal konversi LF/CRLF. |
| 2026-12-18 03:18 UTC | dedicated SAST/secret scan | NOT RUN | `semgrep`, `codeql`, `gitleaks` tidak tersedia di environment. Jangan tafsirkan sebagai zero findings. |
| 2026-12-18 03:18 UTC | SQL runtime verification / `sqlcmd` | NOT RUN | `sqlcmd` tersedia, tetapi tidak ada DB latihan/izin DBA; tidak ada koneksi atau eksekusi skrip. |

## Catatan lanjutan (2026-12-18)

- F1 mulai dikerjakan atas instruksi langsung pengguna; status F0 tidak ditandai lulus. Bukti DBA/SQL runtime dan security integration tetap belum tersedia.
- `database/005_permissions.sql` tidak mengizinkan update metadata delivered pada shipment. Ditambahkan skrip DBA-only `database/006_permissions_delivery.sql` untuk grant kolom terbatas; hash dinormalisasi dan diverifikasi. Belum dijalankan.
- F1 awal diimplementasi atas instruksi pengguna: dashboard, katalog, pembuatan/list/detail/tracking order, pemrosesan/handoff/reject, antrean, pack/ship/deliver API serta halaman MVC per role. Restore locked, Release build 0 warning/error, 15 contract tests lulus (CLI). Belum dites terhadap SQL Server.
- `appsettings.local.json` lokal untuk API dan Web disiapkan/di-ignore Git; connection string belum diisi pengguna. API membaca connection string; Web hanya typed API client.
- SQL error 51005 di 005 berarti principal runtime belum dipetakan; runbook menjelaskan provisioning. Error login dbo berarti identitas yang dipilih sudah menjadi dbo; DBA harus membuat login runtime terpisah. Tidak ada script dieksekusi.
- `global.json` mem-pin SDK 9.0.312 agar restore/build CLI dan VS memakai major/feature band yang sama. Pada 04:45 UTC konfigurasi lokal belum memiliki connection string; nilai kemudian ditambahkan pengguna, lalu diverifikasi sesuai catatan 05:46 UTC di bawah.
- 2026-12-18 05:46 UTC: connection string tersedia hanya di ignored `src/DiTakel.Api/appsettings.local.json`; opsi `TrustServerCertificate` dinormalkan ke `False` agar tidak melemahkan validasi TLS. API berhasil start dan `/health/live` memberi 200; `/health/ready` memberi 503. Probe SQL read-only `SELECT 1` gagal karena sertifikat SQL tidak dipercaya (`TLS_CERTIFICATE`, exit 1); tidak ada DDL/seed/script yang dijalankan. Perlu sertifikat SQL yang valid/trusted pada Windows/SQL Server, bukan mengaktifkan `TrustServerCertificate`.
- 2026-12-18 05:46 UTC: development-only stack trace yang sempat ditambahkan saat diagnosis dihapus agar detail exception tidak masuk log; Release build ulang bersih 0 warning/error dan 15/15 tests lulus. UI/OTP end-to-end belum dapat diverifikasi selama readiness DB 503.

## Review dan keputusan yang masih diperlukan

- Business scope/UAT: Nanang; API/FE-BE contract: Andry, Dicky, Farrel; OTP/security: Agung; environment/Git/DB: Surya; SQL: DBA yang ditunjuk â€” seluruh approval masih mengikuti status PENDING pada BRD.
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

### Sengaja belum dibangun (menunggu keputusan tim; lihat konflik C1â€“C18 spesifikasi 07)

Format resi spesifikasi 07 (8â€“20 tanpa `SIM-`), kurir, tanggal kirim/terima yang diinput, nama penerima, status `CONFIRMED`, jalur cancel, kartu "selesai hari ini", kolom dealer/jumlah item di antrean, urutan antrean terlama dulu, pencarian berdasarkan resi. Ditandai `TODO(spec-07 Cx)` di kode.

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
| API asli + `api_checks.py` (di luar repo) | 44 passed, 0 failed | Role 403/401, scope 404, alur packâ†’shipâ†’deliver, history/audit, rowversion 409, resi duplikat 409, 4 pack paralel â†’ satu sukses, rollback saat insert audit ditolak, deliver gagal tanpa grant 006 |
| Uji izin login runtime | UPDATE/DELETE history & audit ditolak; ubah TrackingNo ditolak; DROP ditolak | Least privilege sesuai 005 + 006 |
| **BUG T03 (Dicky)** | `POST /auth/otp/request` dan `/otp/verify` â†’ 500 | `InvalidOperationException`: atribut validasi `[property: ...]` pada record `OtpRequest`/`OtpVerify`. Perbaikan: hapus target `property:`. Sudah diuji lokal lalu di-revert; tidak di-commit. `CreateOrder` (Andry) memakai pola yang sama |
| Web + API di browser | NOT RUN | Sertifikat dev belum dipercaya di laptop; butuh `dotnet dev-certs https --trust` oleh pemilik laptop |

### Spesifikasi modul 07 dipenuhi (Farrel, 2026-12-18)

Atas arahan Farrel, dokumen 07 menjadi acuan modul gudang bila berbeda dari repo. Dibangun: resi 8â€“20 huruf kapital/angka; tanggal kirim & terima diinput (tidak di masa depan; terima â‰¥ kirim) dengan waktu pencatatan + pelaku tetap dicatat sistem (`database/008` draft); kurir wajib + nama penerima (`007`); kolom antrean/pengiriman sesuai 2.2/2.4; filter status di antrean; kartu "Diterima hari ini"; daftar aktif = SHIPPED; pesan MSG-42/50â€“53/60/61.

| Command | Hasil | Batas |
|---|---|---|
| `dotnet test` | ContractTests 15, UnitTests 120 passed | |
| FT-F-01..12 via API asli + LocalDB (001â€“008) | **12/12 Pass** | Tampilan pesan MSG di Web diuji unit test, belum lewat browser (sertifikat dev belum dipercaya). Login T03 rusak, sesi uji dibuat langsung di DB |
| Belum di modul ini | "Catatan" order dealer | Tidak ada kolom di `sales.Orders`; milik modul buat order dealer (Andry, T06) |

## T03 recovery + Swagger (2026-12-18 06:48 UTC)

- Removed `[property: ...]` validation targets from positional record parameters (`OtpRequest`, `OtpVerify`, `CreateOrder`, `CreateOrderItem`) that caused ASP.NET Core `InvalidOperationException`/500. This corrects the T03 regression recorded by Farrel.
- Added Swashbuckle Swagger UI/document, Development-only and still behind HTTPS loopback guard; `/swagger/v1/swagger.json` returned 200. Duplicate local Dashboard/Warehouse actions were removed so Farrel's module owns those routes.
- Locked restore and Release build succeeded (0 warnings/errors); ContractTests 15/15 and UnitTests 125/125 passed. Web login GET 200; API live 200; readiness remains 503 due SQL TLS certificate trust. Login OTP success remains BLOCKED; no OTP is claimed or exposed.
- Reviewed `Dokumentasi tambahan/01 Kebutuhan dan Business Flow - Nanang.docx`: implementation is not fully aligned. Open spec differences include status model (`CONFIRMED`/`CANCELLED` vs current canonical `READY_FOR_FULFILLMENT`/`REJECTED`), dealer cancel flow absent, catalog price/stock absent, and demo panel currently shows full synthetic phone numbers while doc requests masking. Requires business/contract owner decision before changing shared schema/contracts.

## Sync Farrel ke local (2026-12-18 06:31 UTC)

- `git fetch origin` lalu `git merge --ff-only origin/main`: local `main` fast-forward ke `6781261` (merge PR Farrel); tidak ada push/commit.
- Perubahan lokal dipertahankan via stash sementara, dipulihkan, dan konflik di HomeController, layout, PROGRESS diselesaikan dengan mempertahankan warehouse Area Farrel serta perubahan lokal dashboard/style. Safety stash tetap tersedia sebagai `safety-before-sync-origin-main-2026-12-18`.
- Test project upstream disesuaikan ke `net9.0` + EF InMemory `9.0.14`; controller operations disesuaikan terhadap namespace Dashboard dan DTO `History` baru.
- Verifikasi setelah integrasi: locked restore, Release build (0 warning/error), ContractTests 15/15, UnitTests 125/125. Working tree masih berisi perubahan lokal belum di-commit.

## UI polish (2026-12-18 06:06 UTC)

- CSS Razor dirapikan mengacu palet prototipe DealerTrack (navy/aqua/pink): layout desktop/mobile, navigasi, cards, tabel, form, tombol, login OTP, focus, dan reduced-motion states.
- `dotnet build src/DiTakel.sln --configuration Release --no-restore`: exit 0, 0 warning/error. `git diff --check`: exit 0. Browser visual verification NOT RUN karena host Web di `localhost:7243` sudah tidak berjalan (`ERR_CONNECTION_REFUSED`); perlu dibuka ulang untuk review visual manusia.

## Login E2E attempt (2026-12-18 06:09 UTC)

- Web dan API process aktif: GET `/auth/login` 200, API `/health/live` 200. API `/health/ready` tetap 503; probe SQL read-only terklasifikasi `TLS_CERTIFICATE` (exit 1).
- Login OTP E2E BLOCKED sebelum submit OTP karena API tidak dapat membuka DB dengan TLS tervalidasi. Tidak men-disable certificate validation dan tidak menjalankan DDL/seed atau mengarang hasil login.
- 2026-12-18 06:57 UTC: **ISSUE SEC-DB-TLS-001 â€” HIGH/P1, OPEN**. API readiness/login di mesin lokal terblokir karena sertifikat SQL Server belum dipercaya/terpasang sesuai nama host; koneksi memakai enkripsi dengan verifikasi sertifikat dan readiness 503. Workaround sementara hanya di `src/DiTakel.Api/appsettings.local.json` (file ignored Git): `Encrypt=True;TrustServerCertificate=True`; enkripsi tetap aktif, tetapi identitas server tidak diverifikasi. Jangan salin ke konfigurasi tracked, Docker/production, atau server bersama. Exit condition: server/DBA memasang sertifikat yang valid dan dipercaya klien; kembalikan `TrustServerCertificate=False`, lalu verifikasi `/health/ready` 200 dan catat bukti tersanitasi. GitHub Issue belum dibuat: `gh` CLI tidak terpasang dan sesi GitHub browser belum login; issue dicatat lokal di progress ini.
- 2026-12-18 06:59 UTC: Guard startup SQL yang sebelumnya menolak `TrustServerCertificate=True` tanpa melihat environment diperbaiki: target `DiTakel_Training` dan `Encrypt=True` tetap wajib; bypass sertifikat hanya diizinkan pada `Development`. Build API Release berhasil (exit 0, 0 warning/error). Runtime/readiness belum diverifikasi; restart API di profile Development diperlukan. SEC-DB-TLS-001 tetap HIGH/P1 sampai server memiliki sertifikat tepercaya dan konfigurasi lokal dikembalikan ke `TrustServerCertificate=False`.
- 2026-12-18 07:16 UTC: Referensi `agungiml18/apps-ditekel-mesi` ditinjau pada commit `96a50b9`; referensi memakai Next.js/Supabase, jadi hanya alur dan presentasi yang diadaptasi; stack, security boundary, status, serta kontrak lokal .NET/SQL Server dipertahankan. Diperbaiki `GET /api/v1/dashboard` untuk scope DEALER (dealer sendiri) dan SALES_ADMIN (semua order); dashboard dealer/admin kini menampilkan KPI, CTA, 5 order terbaru, status Indonesia, waktu WIB, empty/error state. Katalog dan daftar pesanan MVC kini menerima search/filter status/tanggal/page/pageSize sesuai query API/OpenAPI; navigasi aktif dan filter responsive dirapikan. `dotnet build src/DiTakel.sln --configuration Release --no-restore` exit 0 (0 warning/error); `git diff --check` exit 0 (hanya warning normal LF/CRLF). Tests, SQL runtime, dan browser visual regression tidak dijalankan pada sesi ini; UI perlu dilihat ulang setelah restart Web/API.

## E2E pemesanan sampai diterima + perbaikan FK (2026-12-18 07:49 UTC)

- Diagnosis `SqlException` awal pada DB disposable: relasi `SalesOrder.History` dikonfigurasi dua kali di EF Core (`SalesOrder.HasMany(...History...)` dan `OrderHistory.HasOne<SalesOrder>().WithMany()`), sehingga model membuat FK bayangan `SalesOrderOrderId` yang tidak ada pada `sales.OrderHistory`.
- Mapping disatukan menjadi satu relasi eksplisit `OrderHistory.OrderId` â†” `SalesOrder.History`; tidak ada perubahan DDL/schema dan tidak ada script dijalankan pada database training pemilik.
- Regression assertion model EF memastikan tepat satu FK `OrderHistory` â†’ `SalesOrder`, memakai `OrderId`, tanpa properti bayangan `SalesOrderOrderId`.
- E2E browser pada LocalDB disposable `DiTakelE2E20261218` berhasil: Dealer login OTP â†’ buat order 2 unit â†’ Admin Penjualan proses + handoff â†’ Gudang pack â†’ ship dengan kurir/resi simulasi â†’ mark diterima dengan penerima fiktif â†’ Dealer melihat status `DELIVERED` dan timeline lengkap.
- Verifikasi DB disposable: `sales.Orders=1`, `sales.OrderHistory=6`, `logistics.Shipments=1`. Database `DiTakel_Training` pada instance SQL bernama pemilik tidak dipakai/diubah.
- `dotnet build .\src\DiTakel.sln -c Release --no-restore`: exit 0, 0 warning/error. `dotnet test .\src\DiTakel.sln -c Release --no-build`: ContractTests 15/15 dan UnitTests 125/125 lulus. Browser apps dan LocalDB disposable dihentikan setelah pemeriksaan.
- Referensi `andrysan007/DealerTrack` ditinjau: stack .NET 10 MVC + EF Core 10, SQL Server/LocalDB; repo tersebut mendokumentasikan satu aplikasi MVC, dan role Dealer/Admin Penjualan/Warehouse saja (bukan role `ADMIN` untuk administrasi sistem). Model DB ada, tetapi arsitekturnya tidak identik dengan DiTakel Web + API.
- Permintaan role `ADMIN` untuk manajemen role, user, dan access/RBAC diterima. Belum diimplementasikan: BRD/PRD saat ini hanya menyetujui 3 role dan mengecualikan CRUD master; perlu desain perubahan kontrak/schema dan kontrol anti-escalation, audit, serta review sebelum SQL/API bersama diubah.

## Admin user + RBAC (2026-12-18 08:21 UTC)

- Menindaklanjuti kebutuhan ADMIN sebagai pengelola user, assignment role, dan akses/RBAC. Role ADMIN terpisah dari SALES_ADMIN; UI Razor `/admin/users` dan `/admin/access`, API terlindungi policy ADMIN + permission, Web tetap memanggil typed API client.
- Fitur user: daftar/cari/page, telepon tersamarkan, tambah akun internal SALES_ADMIN/WAREHOUSE, ubah nama/status/role internal, concurrency rowversion, audit. Dealer dan ADMIN tetap provisioned DBA; akun sendiri tidak dapat diubah; ADMIN tidak dapat dinonaktifkan/diturunkan dari UI dan Admin aktif terakhir dilindungi.
- Fitur RBAC: katalog permission per modul, edit grants untuk role sistem selain ADMIN, validasi ulang permission di API setiap request. Role ADMIN/grant ADMIN immutable; pembuatan role bebas belum tersedia karena sistem saat ini menggunakan role code tetap yang juga menjadi batas authorization.
- SQL `009_admin_rbac.sql` dan `010_admin_rbac_permissions.sql` disiapkan manual. Uji SQL hanya pada LocalDB disposable `DiTakelAdminE2E20261218`: skrip 006â€“010 berhasil; versi 009/010 sukses dijalankan ulang (idempotent); role grants dan akun Admin Demo terverifikasi. Skrip 009 diperbaiki agar memakai `QUOTED_IDENTIFIER ON` dan prasyarat versi mengabaikan 004 yang memang hanya script verifikasi. Tidak ada script yang dijalankan pada instance SQL training pemilik.
- Catatan repo: file tambahan untracked `database/006_permissions_delivery.sql` yang sudah ada sebelum perubahan ini berisi konten tidak valid (`c`); tidak diubah. Script versi 006 yang dipakai dalam uji adalah `database/006_warehouse_delivery_grant.sql`.
- Verifikasi kode: `dotnet build .\\src\\DiTakel.sln -c Release --no-restore` exit 0 (0 warning/error); `dotnet test .\\src\\DiTakel.sln -c Release --no-build` exit 0 (ContractTests 15/15, UnitTests 125/125); `git diff --check` exit 0 (Git hanya memberi peringatan normal LF/CRLF).
- Status: implementasi dan SQL disposable tervalidasi; SQL 009/010 belum diterapkan ke DB pengguna, menunggu review/eksekusi DBA. Browser E2E khusus layar Admin belum dijalankan. Tidak ada commit/push/merge.

## Diagnosis DB `RowVersion` / hash 006 (2026-12-18 08:28 UTC)

- Read-only metadata check pada `SQL Server lokal`, DB `DiTakel_Training`: SchemaVersions berisi 1,2,3,5,6; version 006 tercatat hash `126BBFF7541E6FFD849ACB3B1E947A1892A20A00A32649127B9F4DD798426400`, berbeda dari hash file 006 saat ini. Tidak diedit/dihapus ledger.
- Read-only verifikasi menunjukkan grant UPDATE kolom `DeliveredByUserId` dan `DeliveredUtc` untuk `ditakel_runtime_role` sudah ada; jangan jalankan ulang versi 006. `auth.Users`, `auth.Roles`, `auth.RolePermissions` belum memiliki `RowVersion`; kolom versi 007/008 juga belum ada dan versi 007/008 belum tercatat.
- Akar error `Invalid column name RowVersion`: schema Admin versi 009 belum diterapkan. Urutan DBA setelah review: jalankan 007, 008, 009, 010; kemudian restart API. Sebelum DDL, DBA verifikasi kembali DB target, backup, serta kondisi/isi; tidak ada perubahan database yang dilakukan sesi ini.

## SQL Admin diterapkan ke DB lokal (2026-12-18 08:42 UTC)

- Menindaklanjuti persetujuan eksplisit pemilik DB, backup copy-only dibuat dan `RESTORE VERIFYONLY ... WITH CHECKSUM` berhasil. Lokasi backup lokal tidak dipublikasikan.
- Pada `SQL Server lokal` / `DiTakel_Training`, script 007, 008, 009, 010 masing-masing sukses dijalankan berurutan; 006 tidak dijalankan karena grant-nya sudah ada dan ledger version 6 memiliki hash lama yang berbeda.
- Verifikasi SQL sesudah migrasi: SchemaVersions 007â€“010 tercatat dengan hash script; `auth.Users`, `auth.Roles`, `auth.RolePermissions.RowVersion` ada (SQL Server `timestamp`/rowversion); kolom `Courier`, `RecipientName`, `ShipmentRecordedUtc`, `DeliveryRecordedUtc` ada di `logistics.Shipments`.
- API/Web tidak sedang listening pada localhost:7244/7243 saat pemeriksaan, jadi readiness/login browser pasca-migrasi belum diverifikasi. Tidak ada file aplikasi atau konfigurasi diubah pada langkah DB ini.

## UI polish Admin + dashboard + role scene (2026-12-18 09:13 UTC)

- Admin `/admin/users`: hero + tabs Pengguna/Hak Akses, ringkasan, form onboard yang responsif, search yang mempertahankan query, paging, status/role badges, masking nomor, empty state, serta layout table-scroll. `/admin/access`: role cards, permission dikelompokkan per modul, status grant terlihat, ADMIN protected, least-privilege guidance, dan action/save yang jelas.
- Memperbaiki binding update-user: form kini mengirim field names sesuai `UpdateUserInput`; akun sendiri dan Dealer hanya-baca di UI agar tidak menampilkan aksi yang akan ditolak API.
- Dashboard Dealer/Sales/Admin dan Warehouse diberi hierarchy hero, KPI cards, quick actions yang sesuai role dan section operasional. Dashboard Admin tidak lagi memberi link transaksi Sales yang tidak diizinkan.
- Acuan `Downloads/DiTakel_3D_Animation_Mockup.html` dipakai untuk mengadaptasi engine Canvas 3D isometrik tanpa library luar. Scene unik Dealer/Sales/Admin/Gudang dipilih dari role authenticated di server; selector role mockup dan menu demo yang tidak nyata tidak disalin. Tiap dashboard menampilkan alur tahap, pause/play, reset, zoom, drag/keyboard rotate; `prefers-reduced-motion` mulai dalam keadaan jeda. Sidebar menu tiap role punya hover/focus 3D ringan.
- Browser review lokal setelah login Admin Demo: `/admin/users` dan `/admin/access` berhasil render data (7 user, 4 role, 17 izin); canvas role `admin` memiliki buffer/draw pixels dan accent CSS #a395f5; form edit internal mengirim `UserId, Version, DisplayName, RoleCode, IsActive`; Dealer dan akun sendiri tidak menampilkan form edit.
- Verifikasi: `dotnet build .\\src\\DiTakel.sln -c Release --no-restore` exit 0, 0 warning/error; `node --check src/DiTakel.Web/wwwroot/js/role-scene.js` exit 0; `git diff --check` exit 0 (hanya warning line ending LF/CRLF). Test suite tidak dijalankan.
- Web/API lokal berjalan agar pemilik dapat melihat hasil di localhost; tidak ada commit/push/merge.

## Scene role interaktif ([2026-12-18 09:28 UTC])

- Tahapan alur di scene kini berupa tautan keyboard-accessible menuju fitur yang sudah ada per role: katalog/pesanan, inbox/kelola pesanan, antrean/pengiriman, dan pengguna/matriks akses. Label 3D yang disorot juga menjadi hotspot klik; pointer berubah saat diarahkan. Tautan tetap ke route internal yang memeriksa role/permission; tidak ada endpoint atau transaksi baru.
- Panduan klik/drag diperjelas. Verifikasi: node --check src/DiTakel.Web/wwwroot/js/role-scene.js (exit 0); dotnet build src/DiTakel.sln -c Release --no-restore (exit 0, 0 warning/error); git diff --check (exit 0). Test suite tidak dijalankan.

## Persiapan push & validasi (2026-12-18 09:52 UTC)

- Verifikasi lokal tercatat: SQL 007–010 diterapkan ke `DiTakel_Training`; 006 tidak dijalankan ulang karena hash ledger berbeda dan grant terkait sudah ada. Host/path backup lokal disamarkan pada catatan publik.
- Docker Compose/init database belum tersedia di repo; tidak ada proses database yang otomatis dibuat atau dijalankan oleh aplikasi.
- `dotnet build src/DiTakel.sln -c Release --no-restore` exit 0; `dotnet test src/DiTakel.sln -c Release --no-build --no-restore` exit 0 (140 tests passed); `git diff --check` exit 0.

## Publikasi branch foundation/core (2026-12-18 09:55 UTC)

- Commit a9522a dipush ke origin/foundation/core. Base integration di remote bernama dev (bukan develop); PR harus menargetkan dev.
- Belum merge: dokumen Git repo mewajibkan satu review independen dan shared API/Contracts/SQL membutuhkan review maintainer. GitHub CLI tidak tersedia dan browser GitHub pada sesi ini tidak login; tautan pembuatan PR disediakan pada laporan.
