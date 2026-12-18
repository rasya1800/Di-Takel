# BRD | Petugas Gudang
Status DRAFT. BR-04; FR-07,08,09
## Owner
Farrel Adyatma Alimin. Auth F0, transaksi F1 setelah foundation gate.
## Business flow dan menu
Dashboard → Antrean Fulfillment (READY_FOR_FULFILLMENT/PACKING) → pack → ship dengan resi → Status Pengiriman → deliver. Tidak boleh melihat order sebelum handoff.
## API contract
Operation IDs: Dashboard, WarehouseQueue, WarehouseShipments, WarehouseOrderDetail, WarehousePack, WarehouseShip, WarehouseDeliver. Gunakan `../docs/05-HTTP-CONTRACT.md` dan `../contracts/openapi.v1.json` untuk metode, path, parameter, tipe request/response dan status. Tidak rename sepihak. Frontend route/form sesuai HTTP contract Web; Web hanya typed client, server-side token dan explicit ViewModel. Backend controller/use case di module sesuai owner; tidak mengakses DB dari UI.
## SQL Server
sales.Orders, sales.OrderItems, sales.OrderHistory, logistics.Shipments, audit.Events. Mapping dan constraints lihat `../docs/02-DATABASE.md`. DBA approve semua perubahan schema.
## Security dan acceptance
SEC-07..13,15,17,18,21,22. Resi format [A-Z0-9]{8,20} (spec 07 BR-16), unik, immutable; kurir wajib (Kurir Simulasi A/B/C); tanggal kirim/terima diinput (tidak di masa depan; terima ≥ kirim), waktu pencatatan & pelaku tetap dicatat sistem; tidak ada split; status + shipment/history/audit atomik; scope gudang.
Test IDs: ST-13,14,16,17,20,21,24,25,28; UAT-06,07,10. Semua NOT RUN. Tulis test positif, negatif dan evidence aktual.
## Handoff
PR berisi route/DTO, halaman, policy, unit/integration tests, DB impact dan screenshot tersanitasi. Tidak menandai complete jika test belum berjalan. Review pemilik consumer/provider dan Agung untuk security-sensitive changes.

## Endpoint matrix per role
Base `/api/v1`. BFF header wajib; bearer wajib kecuali dua OTP endpoints.
| Method | Path | Parameter query/path | JSON body | Response sukses |
|---|---|---|---|---|
| GET | `/dashboard` | - | - | 200 Dashboard |
| GET | `/warehouse/queue` | q, page, pageSize | - | 200 OrderPage |
| GET | `/warehouse/shipments` | q, page, pageSize, status | - | 200 OrderPage |
| GET | `/warehouse/orders/{id}` | id | - | 200 OrderDetail |
| POST | `/warehouse/orders/{id}/pack` | id | rowVersion | 200 OrderDetail |
| POST | `/warehouse/orders/{id}/ship` | id | rowVersion, trackingNo | 200 OrderDetail |
| POST | `/warehouse/orders/{id}/deliver` | id | rowVersion | 200 OrderDetail |
