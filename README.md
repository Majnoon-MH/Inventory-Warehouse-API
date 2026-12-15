# Inventory & Warehouse Management System (`inventory-warehouse-api`)
![CI](https://github.com/Majnoon-MH/Inventory-Warehouse-API/actions/workflows/ci.yml/badge.svg)
A reliable, ledger-backed **Inventory & Warehouse Management System** built with **.NET 10**, **ASP.NET Core Web API**, **Entity Framework Core 10**, **SQL Server**, **Keycloak (OIDC / OAuth 2.0)**, and a **React + TypeScript** management dashboard.

---
## Screenshots

### Dashboard & Low-Stock Overview
![Inventory Dashboard](docs/screenshots/dashboard.png)

### Immutable Inventory Ledger & Reconciliation
![Immutable Inventory Ledger](docs/screenshots/ledger.png)

---
## Core Engineering Highlights

- **Immutable Inventory Ledger + Materialized Balances:** Stock is never blindly overwritten. Every operation (`StockIn`, `StockOut`, `Adjustment`, `TransferOut`, `TransferIn`, `Reversal`) appends an immutable `InventoryMovements` record and updates `StockBalances` inside the same SQL Server transaction ([ADR-0002](docs/decisions/0002-ledger-plus-materialized-stock-balance.md)).
- **Atomic Warehouse Transfers:** Completing a transfer deducts the source warehouse, credits the destination warehouse, and writes paired `TransferOut`/`TransferIn` ledger entries inside a single SQL Server transaction.
- **Concurrency & Negative Stock Prevention:** Protected at 3 layers — Domain guard (`InsufficientStockException`), SQL Server `rowversion` optimistic concurrency token, and database `CHECK (OnHandQuantity >= 0)` constraints ([ADR-0003](docs/decisions/0003-concurrency-and-idempotency-strategy.md)).
- **Idempotency:** All mutating stock & transfer endpoints require an `Idempotency-Key` header persisted with a SHA-256 request hash and unique DB index to prevent duplicate movements on retries.
- **Reconciliation Diagnostic:** `GET /api/inventory/reconcile` verifies `StockBalances.OnHandQuantity == SUM(InventoryMovements.QuantityDelta)` without silently modifying the ledger.
- **Keycloak OIDC + RBAC + Resource-Level Authorization:** Strict JWT Bearer validation (`Issuer`, `Audience`, signature, lifetime), role policies (`Administrator`, `WarehouseManager`, `InventoryOperator`, `Viewer`), and `UserWarehouseAccess` enforcement so users cannot access or mutate unassigned warehouses.
- **Clean Architecture Modular Monolith:** `Domain`, `Application`, `Infrastructure`, and `Api` with zero unnecessary boilerplate ([ADR-0001](docs/decisions/0001-modular-monolith-clean-architecture.md)).

---

## Architecture & Documentation

- [Architecture Overview](docs/architecture.md)
- [Database Design & Invariants](docs/database-design.md)
- [Inventory Domain Rules & Lifecycle](docs/inventory-domain-rules.md)
- [Architecture, ERD & Transfer Sequence Diagrams](docs/diagrams/architecture-and-erd.md)
- [Risk Register](docs/risk-register.md)
- [Project Roadmap & MVP Scope](docs/project-roadmap.md)
- [Implementation Status](docs/implementation-status.md)

---

## Quick Start (Docker Compose)

1. Copy `.env.example` to `.env`:
   ```bash
   cp .env.example .env
   ```
2. Start SQL Server, Keycloak (auto-importing `docker/keycloak/inventory-realm.json`), API, and Frontend:
   ```bash
   docker compose up --build
   ```
3. Apply EF Core migrations to SQL Server:
   ```bash
   dotnet ef database update \
     --project src/Inventory.Infrastructure \
     --startup-project src/Inventory.Api \
     --connection "Server=localhost,1433;Database=InventoryWarehouseDb;User Id=sa;Password=DevStrongPass123!;TrustServerCertificate=True;"
   ```
4. Access the services:
   - **Swagger UI:** `http://localhost:5000/swagger`
   - **Health Checks:** `http://localhost:5000/health/live` and `/health/ready`
   - **Frontend Dashboard:** `http://localhost:3000`
   - **Keycloak Admin Console:** `http://localhost:8080` (`inventory` realm)

### Local Dev Accounts (Keycloak Realm Export)
| Username | Password | Role |
|---|---|---|
| `admin` | `Admin123!` | `Administrator` |
| `manager-a` | `Manager123!` | `WarehouseManager` |
| `operator-a` | `Operator123!` | `InventoryOperator` |
| `viewer-a` | `Viewer123!` | `Viewer` |

---

## Running Automated Tests

### Unit Tests & API Security Tests (No SQL Server required)
```bash
dotnet test InventoryWarehouse.sln
```

### Full Integration Tests (Including Real SQL Server Concurrency, Atomic Transfers & Idempotency)
With SQL Server running (e.g. via `docker compose up -d sqlserver`):
```bash
TEST_SQLSERVER_CONNECTION="Server=localhost,1433;Database=InventoryWarehouseTestDb;User Id=sa;Password=DevStrongPass123!;TrustServerCertificate=True;" \
  dotnet test tests/Inventory.IntegrationTests/Inventory.IntegrationTests.csproj
```

---

## Verified Status & Evidence

| Capability | Status | Evidence |
|---|---|---|
| .NET 10 Clean Architecture Build | **Verified** | `dotnet build InventoryWarehouse.sln` — 0 warnings, 0 errors |
| Domain Rules, Validators & Architecture Boundaries | **Verified** | `Inventory.UnitTests` — 29/29 passed |
| API Liveness, Correlation ID, `401`/`403` RBAC | **Verified** | `Inventory.IntegrationTests` — 10/10 passed |
| NuGet Dependency Security | **Verified** | `dotnet list package --vulnerable --include-transitive` — 0 vulnerabilities |
| Frontend TypeScript + Vite Build | **Verified** | `frontend`: `tsc -b && vite build` succeeded |
| Real SQL Server Concurrency, Rollback, Idempotency, Warehouse Isolation | **Implemented (Ready for Local Docker / CI)** | 4 `[SqlServerFact]` tests in `Inventory.IntegrationTests` + `.github/workflows/ci.yml` |
