# DiTakel | Foundation Kit v2
Blueprint Kelompok 2 Secure SDLC & Secure Coding. Referensi asli: `reference/Brief_Kelompok_2.pdf` hlm 2–4. Tahap pertama hanya foundation, bukan implementasi MVP lengkap. Seluruh data fiktif.

## Mulai
1. Review BRD.md, PRD.md, docs/01-ARCHITECTURE.md, docs/05-HTTP-CONTRACT.md, contracts/openapi.v1.json, docs/02-DATABASE.md dan docs/09-DBA-RUNBOOK.md.
2. Tim menyetujui API/DB baseline dan menetapkan GitHub owner, DBA, maintainer, reviewer. Catat di PROGRESS.md. Satu repo private bernama DiTakel.
3. Source foundation berada di `src/` (solution `src/DiTakel.sln`): T00–T04, T05a, dan UI shell awal. Build/test dapat dijalankan lokal; alur SQL/OTP membutuhkan setup DBA dan secrets lokal. Jangan implementasi fitur transaksi sampai F0 disetujui. Gunakan contract fixtures hanya dalam test/design, bukan runtime auth bypass.
4. DBA menjalankan SQL yang telah direview secara manual. Agent tidak mengeksekusi DDL/seed pada DB pengguna.
5. Setelah gate F0 disetujui, masing-masing developer checkout feature branch dari develop dan ikuti dokumen workstream masing-masing.

## Peta dokumen
- AGENTS.md: aturan agent dan scope. BRD.md: kebutuhan bisnis; PRD.md: acceptance produk; TASKS.md: backlog; PROGRESS.md: status.
- brd/: kontrak bisnis per role; workstreams/: panduan kerja keenam anggota, termasuk DBA liaison.
- docs/: arsitektur, database, flow, UI, endpoint, akun demo, RACI, Git, DBA, foundation gate.
- contracts/openapi.v1.json: kontrak API machine-readable. Endpoint fondasi auth tersedia; business endpoints belum didaftarkan (404) agar tidak memberi respons palsu. `docs/05-HTTP-CONTRACT.md` menjelaskan semantik.
- security/: application tier, requirements, DFD/STRIDE, test plan, UAT, SAST, release gate dan RTM. Hasil build/contract tests dicatat di PROGRESS; SQL/OTP security runtime dan dedicated SAST tetap NOT RUN/BLOCKED sampai environment/tooling siap.
- mockup.html: ilustrasi static, bukan implementasi runtime, bukan referensi security.
- .github/: template PR dan contoh CODEOWNERS yang perlu diaktifkan setelah identitas GitHub diketahui.

Port usulan Web 7243, API 7244, HTTPS loopback. SQL Server 2019+ dengan EF Core 9. Tidak ada SMS nyata, layanan production, public deploy, atau koneksi ke database perusahaan. GitHub push/creation oleh tim. Nama DiTakel sesuai permintaan. Semua proposal lain harus ditinjau tim.
