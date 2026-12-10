# Architecture Decision Records (ADR-001..016) — S1 Baseline

Nguồn thẩm quyền: `plans/ERP-DECISIONS.md` §2 (phê duyệt thiết kế theo ủy quyền người dùng ngày 07/12/2026). Mọi ADR ở trạng thái `design_selected` (chưa phải bằng chứng runtime/benchmark/pháp lý; mọi xác minh chạy tại WP-10 và các gate tương ứng).

| ADR | Owner vai trò | Trạng thái | Quyết định cốt lõi | Evidence còn phải thu |
|---|---|---|---|---|
| ADR-001 | Product / Architect | `design_selected` | Build greenfield ERP, S1 thương mại/phân phối VN, đối chiếu VErp/Odoo/ERPNext | Pilot UAT sau gate S1 |
| ADR-002 | Tech Lead | `design_selected` | .NET 10 LTS + ASP.NET Core + EF Core/Npgsql 10 | SCA/SBOM/runtime upgrade trước 05/2028 |
| ADR-003 | Security / Architect | `design_selected` | Shared cell + PostgreSQL `FORCE RLS` + explicit tenant/company scope; 1 tenant 1 writer | V-SEC-01/02, V-ARC-01, pentest độc lập |
| ADR-004 | Finance Architect | `design_selected` | `numeric(28,8)` / FX `numeric(28,12)`, half-up, Q1..Q18, GL bất biến + deferred balance trigger | V-ACC-01..07, chữ ký chuyên gia kế toán |
| ADR-005 | Platform / SRE | `design_selected` | FPT Cloud VN (HN primary, HCM DR), CloudNativePG PG18 sync multi-AZ + Barman Cloud PITR | Xác nhận failure domain, SLA, giá, L8 |
| ADR-006 | Integration | `design_selected` | S1: PostgreSQL transactional outbox + ordered stream lease + inbox dedup + durable job | V-EVT-01 (late commit, stale lease, reorder) |
| ADR-007 | DBA | `design_selected` | Partition tháng `journal_line`/`stock_movement` (`posting_date`), `audit_event`/`outbox` (`created_at`) | Matrix PG17/18 + EXPLAIN/load L1..L7 |
| ADR-008 | Data Lead | `design_selected` | S1 operational read models có watermark + PG search; E mới thêm Kafka → ClickHouse | ACL/watermark/reconciliation tests |
| ADR-009 | Localization | `design_selected` | Country pack VN versioned (`TT99` mặc định, `TT133`/`TT58` độc lập fail-closed); VNPT Invoice/SmartCA | Văn bản gốc TT58, sandbox/chứng thư vendor |
| ADR-010 | Design Lead | `design_selected` | React 19/TS/Vite + `@erp/design-system` + TanStack Query/Table + RHF/Zod | G0-ux human formative + summative WCAG |
| ADR-011 | Tech / Security | `design_selected` | Typed config registry, CAS publish, approval bound checksum, deny-wins, không eval SQL/JS | X-06, revoke/invalidation runtime |
| ADR-012 | Web / Security | `design_selected` | Private React/BFF `no-store`; public opt-in Next.js (S2) | X-09/10 tại S2 |
| ADR-013 | Architect | `design_selected` | Modular monolith, vertical slices, 1 `ErpDbContext` UoW, UUIDv7 ở app, decimal strings, Problem Details | H1-05 analyzers + contract tests |
| ADR-014 | Architect / Security | `design_selected` | S1 cùng home cell; E/T mới federated group đa residency | Ngoài scope S1 |
| ADR-015 | Security | `design_selected` | Policy service nội bộ .NET (485 explicit permission keys + ABAC + masking + SOD-01..16) | V-SEC-01, SoD deny matrix |
| ADR-016 | Identity | `design_selected` | Keycloak tự vận hành tại VN (shared realm/cohort, 2+ instances, IdP DB riêng), OIDC BFF + MFA/step-up | Live JWKS/step-up/backchannel logout tests |
