# Business Requirements Document | DiTakel
Versi 2.0 | Draft untuk persetujuan tim | Sumber: brief hlm 2â€“4.

## Tujuan
Mendukung dealer memesan produk simulasi dan melihat riwayat pengiriman, admin memproses order, petugas gudang memenuhi dan mengirim. Latihan membuktikan Secure SDLC dari kebutuhan sampai release gate; bukan aplikasi produksi.

## Stakeholder dan nilai bisnis
| ID | Stakeholder | Kebutuhan | Ukuran penerimaan |
|---|---|---|---|
| BR-01 | Dealer | Katalog dan pemesanan tanpa proses manual | Order multi-item valid masuk SUBMITTED |
| BR-02 | Dealer | Transparansi status | Hanya order sendiri, timeline dan resi setelah ship |
| BR-03 | Sales Admin | Antrean pesanan dan handoff | Review, process, handoff; rejection beralasan |
| BR-04 | Warehouse | Antrean fulfillment | Pack, ship dengan resi unik, deliver |
| BR-05 | Semua | Login OTP tanpa password | 2 akun/role, one-time, TTL, throttle, simulasi lokal |
| BR-06 | Tim/reviewer | Traceability dan keamanan | Security docs, evidence, SAST triage/rescan, UAT, release gate |
| BR-07 | Admin Sistem | Kelola pengguna internal dan konfigurasi permission per role | Perubahan akses langsung berlaku, diaudit, self-change ditolak, Admin terakhir terlindungi |

## Scope dan keputusan bisnis
Satu order 1â€“20 produk unik, qty 1â€“999 per produk, alamat fiktif dari master dealer. Tidak ada harga, pembayaran, stok aktual, integrasi ERP/SMS/kurir, registrasi, password, CRUD master via UI, cancel dealer, split shipment. Admin memproses seluruh order; gudang hanya order yang sudah handoff. Status canonical di sales.Orders: SUBMITTED â†’ PROCESSING â†’ READY_FOR_FULFILLMENT â†’ PACKING â†’ SHIPPED â†’ DELIVERED. REJECTED terminal dari SUBMITTED/PROCESSING. Rincian `docs/03-BUSINESS-FLOW.md`. Rejection dan status antara merupakan rancangan tambahan.

## Boundary scope
F0: solution Web/API/Contracts, shared layout, DB scripts, auth OTP lokal, bearer, RBAC, service interface, OpenAPI, test infrastructure, route/contract fixtures untuk pengembangan. Belum ada implementasi transaksi katalog/order/sales/gudang; route belum siap tidak boleh memberi success palsu. F1: seluruh business flow dikerjakan paralel per modul setelah F0 diterima. F2: integrasi, pengujian, SAST dan submission.

## BRD turunan
`brd/01-AUTH.md`, `brd/02-DEALER.md`, `brd/03-SALES.md`, `brd/04-WAREHOUSE.md`. FR dan SEC tetap mengacu PRD dan security/02. Kontrak HTTP disepakati sebelum coding; perubahan melalui PR dan review pemilik consumer/provider serta DBA bila berdampak schema.

## Persetujuan (belum ditandatangani)
| Area | Reviewer usulan | Status |
|---|---|---|
| Business scope & UAT | Nanang | PENDING |
| API dan FE/BE contract | Andry, Dicky, Farrel | PENDING |
| OTP/security | Agung | PENDING |
| Environment/Git/DBA liaison | Surya | PENDING |
| Database | DBA yang ditunjuk tim | PENDING |
