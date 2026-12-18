# Implementation Backlog | DiTakel
All tasks TODO. F0 only on initial prompt. IDs preserved for RTM.

| ID | Phase | Owner proposal | Task | Dependencies / acceptance |
|---|---|---|---|---|
| T00 | F0 | Dicky + all devs | scaffold solution, review contract, repo workflow | BRD/DB reviewed, build or blocker |
| T01 | F0 | Dicky + DBA | shared entities, state machine, DTOs, SQL scripts | T00; mapping, constraints, seed, DBA review |
| T02 | F0 | Dicky + Surya | security middleware, BFF key, local TLS/config, CI skeleton | T00; two hosts fail closed |
| T03 | F0 | Dicky + Agung | OTP/session API and Web BFF auth | T01,T02; SEC-01..06,21..24 |
| T04 | F0 | Dicky + Agung | role policies, dealer scope primitives and contract tests | T03; unauthorized denied |
| T05a | F0 | Andry + all devs | shared layout, role shell, placeholder navigation | T04; no live business fake |
| T05 | F1 | Andry | dealer catalog & role dashboard UI | F0 accepted; FR-02 |
| T06 | F1 | Andry | dealer create/list/detail/tracking | T05; FR-03,04; idempotency |
| T07 | F1 | Dicky | sales inbox/detail/process/reject/handoff | F0; FR-05,06; integration T06 |
| T08 | F1 | Farrel | warehouse queue/pack/ship/deliver, tracking projection | F0; FR-07,08; integration T07 |
| T09 | F1 | all devs | role dashboard aggregates, audit, end-to-end timeline | T06..08; FR-09,10 |
| T10 | F2 | Farrel + Agung + Nanang | integration, security tests, UAT | real SQL test with approval |
| T11 | F0/F2 | Agung + devs | initial foundation SAST then full scan/triage/fix/rescan | real evidence only |
| T12 | F2 | Surya + DBA | demo deployment/backup/rollback/release gate | T10,T11 |
| T13 | F2 | all | final presentation, Git, ZIP | T12 approved |
| T14 | F1 | Dicky + maintainer + DBA | ADMIN system role, managed users, permission matrix, audited live RBAC | FR-12; SQL 009-010 manually reviewed/applied; self/last-admin and direct-route denial tests |

F1 can implement in parallel against contract fixtures and test seeded orders, but end-to-end integration follows workflow. Never modify shared SQL/status contracts without review. T05a separate from T05. F0 gate docs/10. T11 initial scan only in F0; full application scan later.
