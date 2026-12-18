# Database F0

Semua skrip di direktori ini disiapkan untuk **review/eksekusi manual DBA**. Aplikasi tidak menjalankan DDL, seed, atau migration saat startup. DBA membuat database latihan terisolasi bernama `DiTakel_Training`, memeriksa target `DB_NAME()` pada tiap skrip, lalu menjalankan 001, 002, 003, meninjau hasil 004, membuat principal runtime, menjalankan 005–008 sesuai dependency fulfillment, kemudian 009 (Admin/RBAC) dan 010 (grants runtime admin). Jangan arahkan skrip ke database perusahaan/produksi.

`SchemaVersions.ScriptHash` adalah SHA-256 UTF-8 atas isi berkas dengan literal hash `0x` + 64 digit hex dinormalisasi menjadi 64 nol. Perubahan berkas setelah pernah diterapkan menyebabkan hash mismatch dan memerlukan review serta skrip versi baru; jangan edit/ulang versi yang sudah diterapkan. Skrip 004 bersifat read-only dan tidak dicatat sebagai versi skema.

## Konfigurasi lokal (setelah DBA menyiapkan DB)

Simpan secrets dengan .NET User Secrets atau file `appsettings.local.json` lokal yang di-ignore Git. Jangan menaruh secrets pada file appsettings yang dilacak Git. Kedua project menggunakan `Security:BffKey` yang sama (random minimal 32 byte). API juga memerlukan `ConnectionStrings:DiTakel` dengan enkripsi TLS SQL aktif, `Simulation:Enabled` yang eksplisit, dan dua HMAC key base64 terpisah (masing-masing minimal 32 byte decoded). Web juga harus mengaktifkan `Simulation:Enabled` secara eksplisit. Nilai simulasi default `false`.

```powershell
dotnet user-secrets set "Security:BffKey" "<random-value-minimum-32-bytes>" --project src/DiTakel.Api
dotnet user-secrets set "Security:BffKey" "<same-random-value>" --project src/DiTakel.Web
dotnet user-secrets set "ConnectionStrings:DiTakel" "<encrypted-local-sql-connection-string>" --project src/DiTakel.Api
dotnet user-secrets set "Simulation:Enabled" "true" --project src/DiTakel.Api
dotnet user-secrets set "Simulation:Enabled" "true" --project src/DiTakel.Web
dotnet user-secrets set "Simulation:OtpHmacKey" "<base64-random-32-byte-key>" --project src/DiTakel.Api
dotnet user-secrets set "Simulation:RateLimitHmacKey" "<different-base64-random-32-byte-key>" --project src/DiTakel.Api
```

Trust ASP.NET Core development certificate locally, then run each host in its own terminal:

```powershell
dotnet run --project src/DiTakel.Api --launch-profile https
dotnet run --project src/DiTakel.Web --launch-profile https
```

API listens on HTTPS loopback `7244`; Web on HTTPS loopback `7243`. Never set `TrustServerCertificate=True` in tracked/shared configuration or outside Development. A temporary local-only Development exception is recorded as HIGH/P1 in `PROGRESS.md`; remove it when SQL Server presents a trusted certificate. Never bind a public interface, put credentials in tracked `appsettings*.json`, or enable simulation outside Development. Readiness is 503 until the DBA-created DB is reachable. This setup is not a production authentication design.


Sebelum menjalankan 005, DBA harus membuat database principal ditakel_runtime yang dipetakan ke login/identitas service runtime yang benar (bukan db_owner). Untuk login server yang sudah disiapkan DBA: USE [DiTakel_Training]; CREATE USER [ditakel_runtime] FOR LOGIN [<login-runtime-yang-disetujui>];. Untuk Windows/managed identity, map principal sesuai kebijakan SQL Server. Jangan menyimpan kredensial nyata di repo. Error 51005 berarti prasyarat ini belum ada; 005 belum memberi grant dan dapat dijalankan ulang setelah user dibuat.


Sebelum menjalankan 005, DBA harus membuat database principal ditakel_runtime yang dipetakan ke login/identitas service runtime yang benar (bukan db_owner). Untuk login server yang sudah disiapkan DBA: USE [DiTakel_Training]; CREATE USER [ditakel_runtime] FOR LOGIN [<login-runtime-yang-disetujui>];. Untuk Windows/managed identity, map principal sesuai kebijakan SQL Server. Jangan menyimpan kredensial nyata di repo. Error 51005 berarti prasyarat ini belum ada; 005 belum memberi grant dan dapat dijalankan ulang setelah user dibuat.

### Connection string lokal di appsettings

Connection string hanya di API/backend, tidak pernah di Web/frontend. Untuk kebutuhan lokal, simpan di `src/DiTakel.Api/appsettings.local.json` (file ini di-ignore Git dan dibaca oleh API; jangan ikut commit):

```json
{
  "ConnectionStrings": {
    "DiTakel": "Server=localhost;Database=DiTakel_Training;User Id=ditakel_runtime_login;Password=<password-runtime>;Encrypt=True;TrustServerCertificate=False"
  }
}
```

Ganti server dan kredensial sesuai login runtime yang dibuat DBA. Jangan commit file ini. Jangan menaruh connection string di `src/DiTakel.Web`.
