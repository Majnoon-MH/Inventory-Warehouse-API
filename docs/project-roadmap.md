# Project Roadmap & MVP Scope

## MVP Scope Classification

### Must Have (MVP Core — Phases 0–4)
- Clean Architecture .NET 8 solution (`Domain`, `Application`, `Infrastructure`, `Api`, `UnitTests`, `IntegrationTests`)
- Product & Category management (unique SKU, optional barcode, UoM, minimum stock threshold, soft deactivation, pagination/filtering/sorting)
- Warehouse management (unique code, address, activation/deactivation)
- Immutable `InventoryMovements` ledger + materialized `StockBalances`
- Core inventory operations: Stock In, Stock Out, Stock Adjustment (with reason), Atomic Warehouse Transfers (`Pending` -> `Completed` / `Cancelled`)
- Negative stock prevention (domain + SQL conditional update + DB `CHECK` constraint)
- Concurrency protection (`rowversion` + atomic conditional update) & Idempotency (`Idempotency-Key`)
- Inventory reconciliation diagnostic endpoint
- Core reports: Current Stock, Low Stock, Movement History, Warehouse Summary
- Keycloak OIDC / JWT Bearer auth, RBAC (`Administrator`, `WarehouseManager`, `InventoryOperator`, `Viewer`), and `UserWarehouseAccess` resource-level authorization
- Serilog structured logging, RFC 7807 `ProblemDetails`, FluentValidation, Swagger/OpenAPI, Health Checks
- xUnit unit tests + SQL Server integration tests covering all 10 Critical Acceptance Scenarios

### Should Have (Phases 5–6)
- Movement Reversal (compensating ledger entry with single-reversal guarantee)
- React + TypeScript management dashboard (Phase 5) connected to Keycloak & API
- Docker + Docker Compose (`api`, `sqlserver`, `keycloak`) + GitHub Actions CI workflow + portfolio-grade `README.md` (Phase 6)

### Nice to Have (Deferred to Optional Phase 7 — Requires Separate Justification)
- Reserved Stock / Order Allocation
- Multi-stage Transfer Lifecycle (`InTransit`, `PartiallyReceived`)
- Unit-of-measure conversions
- Redis caching, Background Jobs, Low-Stock Notifications, Advanced Analytics

---

## Phased Delivery Plan

| Phase | Name | Status | Acceptance Gate |
|---|---|---|---|
| **Phase 0** | Risk Analysis & Domain Design | In Progress (awaiting approval) | Docs, ERD, domain rules, risk register, and ADRs approved |
| **Phase 1** | Foundation | Not Started | Solution builds, EF Core schema & initial migration ready, basic tests pass |
| **Phase 2** | Core Business Logic | Not Started | Products, Warehouses, Ledger, Stock In/Out/Adjust, Atomic Transfers implemented & tested |
| **Phase 3** | Security | Not Started | Keycloak realm + JWT + RBAC + Warehouse-level authorization enforced & tested |
| **Phase 4** | Quality & Reliability | Not Started | Concurrency, Idempotency, Reconciliation, Serilog, ProblemDetails, Health Checks, full test suite |
| **Phase 5** | Frontend | Not Started | Functional React + TypeScript dashboard respecting backend permissions |
| **Phase 6** | Delivery & Presentation | Not Started | Docker Compose, GitHub Actions CI, complete README & documentation verified |
| **Phase 7** | Optional Enhancements | Not Started | Deferred; each item requires business/technical justification |
