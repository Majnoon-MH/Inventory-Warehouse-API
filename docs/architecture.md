# Architecture Overview — Inventory & Warehouse Management System

> **Status:** Phase 0 proposal — pending approval before Phase 1 implementation.

## 1. Architectural Style

We use a **Clean Architecture Modular Monolith** in **.NET 10** with **ASP.NET Core Web API**, **Entity Framework Core 10**, **SQL Server**, and **Keycloak (OIDC / OAuth 2.0)**.

### Why this architecture?
- **Single deployable unit:** Simple local development, atomic SQL Server transactions across products, warehouses, balances, and ledger entries without distributed transaction overhead.
- **Clear dependency direction:** Domain rules have zero framework or database dependencies and can be unit-tested in isolation.
- **No unnecessary abstractions:** No MediatR, no generic repositories, no Event Sourcing, no microservices. Application services depend directly on an `IAppDbContext` interface implemented by EF Core `AppDbContext`.

---

## 2. Solution Structure

```text
inventory-warehouse-api/
├── src/
│   ├── Inventory.Domain/          # Entities, value rules, enums, domain exceptions (zero external deps)
│   ├── Inventory.Application/     # Use-case services, DTOs, FluentValidation validators, IAppDbContext, auth contracts
│   ├── Inventory.Infrastructure/  # EF Core AppDbContext, entity configs, migrations, SQL Server concurrency/idempotency, Keycloak JWT & resource auth
│   └── Inventory.Api/             # Minimal/Controller endpoints, ProblemDetails exception handler, Serilog, Swagger, HealthChecks
├── tests/
│   ├── Inventory.UnitTests/       # Pure domain & validator tests (fast, no DB required)
│   └── Inventory.IntegrationTests/# WebApplicationFactory + real SQL Server (Docker/Testcontainers) tests
├── frontend/                      # Phase 5: React + TypeScript management dashboard
├── docker/
│   └── keycloak/                  # Version-controlled Keycloak realm export for reproducible local setup
├── docs/                          # Architecture, DB design, domain rules, risk register, ADRs, diagrams
├── .github/workflows/             # Phase 6: CI build + unit + SQL Server integration tests
├── docker-compose.yml             # API + SQL Server + Keycloak
└── InventoryWarehouse.sln
```

---

## 3. Dependency Rules

- `Inventory.Domain` -> *(no project references)*
- `Inventory.Application` -> `Inventory.Domain`
- `Inventory.Infrastructure` -> `Inventory.Application`, `Inventory.Domain`
- `Inventory.Api` -> `Inventory.Application`, `Inventory.Infrastructure` *(for DI wiring only; controllers call Application services, never `AppDbContext` directly)*

---

## 4. Cross-Cutting Concerns

| Concern | Approach |
|---|---|
| **Validation** | FluentValidation in `Inventory.Application` + domain guards in `Inventory.Domain` + DB constraints in SQL Server. |
| **Error Handling** | Global exception handler returning RFC 7807 `ProblemDetails` with `CorrelationId`; internal stack traces hidden in production. |
| **Logging & Audit** | Serilog structured logging with Correlation IDs (sensitive headers/tokens scrubbed) + persistent `InventoryMovements` and `AuditLogs` tables. |
| **Authentication** | Keycloak OIDC / JWT Bearer (`Issuer`, `Audience`, signature, and expiration strictly validated). |
| **Authorization** | Role policies (`Administrator`, `WarehouseManager`, `InventoryOperator`, `Viewer`) + backend `IWarehouseAuthorizationService` enforcing `UserWarehouseAccess`. |
| **Health Checks** | `/health/live` (process liveness) and `/health/ready` (SQL Server connectivity). |
| **API Documentation** | Swagger / OpenAPI with JWT Bearer auth definition and request/response schemas. |

---

## 5. Multi-Tenancy Decision

**Single-organization** model in MVP. Multi-tenancy is explicitly excluded unless a business requirement emerges, avoiding tenant-filtering complexity and data-leakage risk.
