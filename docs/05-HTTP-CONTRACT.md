# API and Web HTTP Contract v1
Status DRAFT baseline, approve before code. API base `https://localhost:7244/api/v1`; all routes JSON camelCase; Web `https://localhost:7243`. `contracts/openapi.v1.json` contains complete typed schemas, role, parameter bounds, status responses. Both documents must change together. Health routes outside versioned business API: GET /health/live anonymous loopback 200, GET /health/ready BFF key 200/503, minimal body no sensitive detail.

## Backend endpoint matrix
All require BFF service key header, protected routes also Authorization Bearer opaque API token. ANONYMOUS = no user bearer, still BFF key. ALL = authenticated roles. No cookies on API. No client-generated actor/role/DealerId. No GET mutation (session last-seen metadata exception only).

| Operation ID | Method / Path | Role | Parameters | Body schema | Success |
|---|---|---|---|---|---|
| AuthRequest | POST `/auth/otp/request` | ANONYMOUS | — | OtpRequest | 200 OtpResponse |
| AuthVerify | POST `/auth/otp/verify` | ANONYMOUS | — | OtpVerify | 200 AuthSession |
| AuthMe | GET `/auth/me` | ALL | — | — | 200 Actor |
| AuthLogout | POST `/auth/logout` | ALL | — | — | 204 no body |
| Dashboard | GET `/dashboard` | ALL | — | — | 200 Dashboard |
| DealerCatalog | GET `/dealer/catalog` | DEALER | q, page, pageSize | — | 200 ProductPage |
| DealerCreateOrder | POST `/dealer/orders` | DEALER | — | CreateOrder | 201 OrderCreated |
| DealerOrders | GET `/dealer/orders` | DEALER | q, page, pageSize, status, from, to | — | 200 OrderPage |
| DealerOrderDetail | GET `/dealer/orders/{id}` | DEALER | id (path) | — | 200 OrderDetail |
| DealerTracking | GET `/dealer/orders/{id}/tracking` | DEALER | id (path) | — | 200 Tracking |
| SalesInbox | GET `/sales/inbox` | SALES_ADMIN | q, page, pageSize | — | 200 OrderPage |
| SalesOrders | GET `/sales/orders` | SALES_ADMIN | q, page, pageSize, status, from, to | — | 200 OrderPage |
| SalesOrderDetail | GET `/sales/orders/{id}` | SALES_ADMIN | id (path) | — | 200 OrderDetail |
| SalesProcess | POST `/sales/orders/{id}/process` | SALES_ADMIN | id (path) | Command | 200 OrderDetail |
| SalesHandoff | POST `/sales/orders/{id}/handoff` | SALES_ADMIN | id (path) | Command | 200 OrderDetail |
| SalesReject | POST `/sales/orders/{id}/reject` | SALES_ADMIN | id (path) | Reject | 200 OrderDetail |
| WarehouseQueue | GET `/warehouse/queue` | WAREHOUSE | q, page, pageSize | — | 200 OrderPage |
| WarehouseShipments | GET `/warehouse/shipments` | WAREHOUSE | q, page, pageSize, status | — | 200 OrderPage |
| WarehouseOrderDetail | GET `/warehouse/orders/{id}` | WAREHOUSE | id (path) | — | 200 OrderDetail |
| WarehousePack | POST `/warehouse/orders/{id}/pack` | WAREHOUSE | id (path) | Command | 200 OrderDetail |
| WarehouseShip | POST `/warehouse/orders/{id}/ship` | WAREHOUSE | id (path) | Ship | 200 OrderDetail |
| WarehouseDeliver | POST `/warehouse/orders/{id}/deliver` | WAREHOUSE | id (path) | Command | 200 OrderDetail |

## Shared input/output conventions
`id`, `productId`, `orderId`: positive bigint; `clientRequestId`: UUID nonempty; `rowVersion`: base64 exactly 8 decoded bytes. `q` max 100 chars, trim; `page` 1..10000 default 1; `pageSize` 1..100 default 20. Date filters `from`/`to` ISO yyyy-MM-dd inclusive WIB calendar dates converted to UTC [from,to+1day), validate from<=to, max span 366d if both provided. Status enum in OpenAPI; sort order lists CreatedUtc desc, OrderId desc, except WarehouseQueue: oldest READY_FOR_FULFILLMENT entry first (T08 / spec 07 FR-11.1, pending review); catalog ProductName asc, ProductId asc. No arbitrary sort. Search orderNo, catalog code/name; WarehouseShipments also matches trackingNo (T08 / spec 07 FR-13.1, pending review); do not search foreign records. `OrderPage` = items/page/pageSize/totalCount, no other roles' data. Warehouse shipment list returns order summaries; detail returns tracking. Dashboard count entries only within role scope (dealer own, sales all, warehouse handoff onwards); recentOrders max 10. IDs are JSON numbers for server-side .NET deserialization; never convert them through unsafe JS number handling. UTC ISO 8601 dates; UI WIB.

Create requires active products, unique 1–20 items, qty 1..999, DB snapshot and owner from actor. 201 + relative Location on first create, identical normalized items retry returns 200 original creation receipt (status SUBMITTED, original qty/date even after transitions); mismatched same key 409. OrderNo generated server-side unique DT- plus GUID N. Commands accept rowVersion; return updated OrderDetail incl new rowVersion. Reject reason trim 5..300; tracking trim upper ASCII [A-Z0-9]{8,20} (T08 / spec 07 BR-16, pending review), globally unique. Status and shipment/history/audit atomic. Strict JSON DTOs reject unexpected properties; no partial data. Auth OTP response includes raw simulationOtp only in successful API-to-Web response; no storage/log or browser API request. AuthMe includes dealerAddress only for dealer; no phone/token. Web vault access token not returned to browser. No automatic retry on mutation. Body max 128KiB; reject unsupported content type (415) or size (413) at host; map generic errors safely.

## Error contract
Problem JSON `application/problem+json`, e.g. `{ "title":"Konflik data", "status":409, "code":"STALE_VERSION", "traceId":"example" }`. Optional field errors only safe DTO validation. 400 INVALID_REQUEST / INVALID_OTP; 401 UNAUTHENTICATED; 403 FORBIDDEN; 404 NOT_FOUND (incl ownership and out-of-scope warehouse); 409 STALE_VERSION / INVALID_TRANSITION / DUPLICATE_TRACKING / IDEMPOTENCY_CONFLICT; 429 RATE_LIMIT + Retry-After seconds; 500 INTERNAL_ERROR; 503 UNAVAILABLE. 501 NOT_IMPLEMENTED only F0 authorized placeholder (or omit route 404). No raw exception, SQL, tokens, phone, OTP, or resource-existence leak. Web GET unauthorized may redirect local login; browser forms use antiforgery and redirect 303 after success except request OTP renders no-store response immediately.

## Frontend route contract (browser only)
| Method | MVC route | Calls API / behavior |
|---|---|---|
| GET | /auth/login | local form, simulation guard |
| POST | /auth/otp/request | AuthRequest; phone from form, binding from Web vault |
| POST | /auth/otp/verify | AuthVerify; challengeId/code form, binding from Web vault |
| POST | /auth/logout | AuthLogout; clear cookie/vault |
| GET | /dashboard | AuthMe, Dashboard |
| GET | /dealer/catalog | DealerCatalog |
| GET | /dealer/orders/new | DealerCatalog + AuthMe, local request ID |
| POST | /dealer/orders | DealerCreateOrder |
| GET | /dealer/orders | DealerOrders |
| GET | /dealer/orders/{id} | DealerOrderDetail + DealerTracking as needed |
| GET | /sales/inbox | SalesInbox |
| GET | /sales/orders | SalesOrders |
| GET | /sales/orders/{id} | SalesOrderDetail |
| POST | /sales/orders/{id}/process | SalesProcess |
| POST | /sales/orders/{id}/handoff | SalesHandoff |
| POST | /sales/orders/{id}/reject | SalesReject |
| GET | /warehouse/queue | WarehouseQueue |
| GET | /warehouse/shipments | WarehouseShipments |
| GET | /warehouse/orders/{id} | WarehouseOrderDetail |
| POST | /warehouse/orders/{id}/pack | WarehousePack |
| POST | /warehouse/orders/{id}/ship | WarehouseShip |
| POST | /warehouse/orders/{id}/deliver | WarehouseDeliver |
| GET | /admin/users | AdminUsersView; masked phone; bounded search/paging |
| POST | /admin/users | AdminUsersManage; creates only SALES_ADMIN/WAREHOUSE accounts |
| PUT | /admin/users/{id} | AdminUsersManage; rowversion; no self-change/last-admin lockout |
| GET | /admin/roles | AdminRbacView; static role catalog + effective grants |
| PUT | /admin/roles/{roleCode}/permissions | AdminRbacManage; non-ADMIN roles only; rowversion + audit |

MVC forms only explicit fields from body schema excluding server-only bindingToken. All unsafe Web routes antiforgery. Use local CSS/JS; no API bearer or key in HTML. Role check both hosts. API auth endpoints have independent simulation gates. Web protected actions validate current user via AuthMe; safe error handling and no-store. F0 login/logout and shell only; no business mock routes returning success in real runtime.
