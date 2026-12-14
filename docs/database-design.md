# Database Design — Inventory & Warehouse Management System

> **Status:** Phase 1 implemented — EF Core 10 `InitialCreate` migration generated.  
> **Database Engine:** Microsoft SQL Server (2022) via Entity Framework Core 10.

## 1. Core Tables & Schema

### 1.1 `Categories`
- `Id` (`uniqueidentifier`, PK)
- `Name` (`nvarchar(100)`, NOT NULL, UNIQUE)
- `Description` (`nvarchar(500)`, NULL)
- `IsActive` (`bit`, NOT NULL, default `1`)
- `CreatedAtUtc`, `UpdatedAtUtc` (`datetime2`, NOT NULL)

### 1.2 `Products`
- `Id` (`uniqueidentifier`, PK)
- `Sku` (`nvarchar(64)`, NOT NULL, UNIQUE)
- `Barcode` (`nvarchar(64)`, NULL, UNIQUE filtered `WHERE Barcode IS NOT NULL`)
- `Name` (`nvarchar(200)`, NOT NULL)
- `Description` (`nvarchar(1000)`, NULL)
- `CategoryId` (`uniqueidentifier`, FK -> `Categories.Id`, NOT NULL)
- `UnitOfMeasure` (`nvarchar(16)`, NOT NULL — e.g. `PCS`, `KG`, `L`, `BOX`)
- `UnitPrice` (`decimal(18,2)`, NOT NULL, `CHECK (UnitPrice >= 0)`)
- `MinimumStockThreshold` (`decimal(18,4)`, NOT NULL, `CHECK (MinimumStockThreshold >= 0)`)
- `IsActive` (`bit`, NOT NULL, default `1`)
- `CreatedAtUtc`, `UpdatedAtUtc` (`datetime2`, NOT NULL)

### 1.3 `Warehouses`
- `Id` (`uniqueidentifier`, PK)
- `Code` (`nvarchar(32)`, NOT NULL, UNIQUE)
- `Name` (`nvarchar(150)`, NOT NULL)
- `AddressLine1` (`nvarchar(250)`, NOT NULL)
- `City` (`nvarchar(100)`, NOT NULL)
- `Country` (`nvarchar(100)`, NOT NULL)
- `IsActive` (`bit`, NOT NULL, default `1`)
- `CreatedAtUtc`, `UpdatedAtUtc` (`datetime2`, NOT NULL)

### 1.4 `UserWarehouseAccess` (Resource-Level Authorization)
- `Id` (`uniqueidentifier`, PK)
- `UserId` (`nvarchar(128)`, NOT NULL — Keycloak `sub` claim)
- `WarehouseId` (`uniqueidentifier`, FK -> `Warehouses.Id`, NOT NULL)
- `AssignedAtUtc` (`datetime2`, NOT NULL)
- `AssignedByUserId` (`nvarchar(128)`, NOT NULL)
- **Constraint:** `UNIQUE (UserId, WarehouseId)`

### 1.5 `StockBalances` (Materialized Current Stock)
- `Id` (`uniqueidentifier`, PK)
- `WarehouseId` (`uniqueidentifier`, FK -> `Warehouses.Id`, NOT NULL)
- `ProductId` (`uniqueidentifier`, FK -> `Products.Id`, NOT NULL)
- `OnHandQuantity` (`decimal(18,4)`, NOT NULL, `CHECK (OnHandQuantity >= 0)`)
- `RowVersion` (`rowversion`, NOT NULL — optimistic concurrency token)
- `UpdatedAtUtc` (`datetime2`, NOT NULL)
- **Constraints:** `UNIQUE (WarehouseId, ProductId)`, `CHECK (OnHandQuantity >= 0)`

### 1.6 `InventoryMovements` (Immutable Authoritative Ledger)
- `Id` (`uniqueidentifier`, PK)
- `WarehouseId` (`uniqueidentifier`, FK -> `Warehouses.Id`, NOT NULL)
- `ProductId` (`uniqueidentifier`, FK -> `Products.Id`, NOT NULL)
- `MovementType` (`nvarchar(32)`, NOT NULL — `StockIn`, `StockOut`, `Adjustment`, `TransferOut`, `TransferIn`, `Reversal`)
- `QuantityDelta` (`decimal(18,4)`, NOT NULL, `CHECK (QuantityDelta <> 0)`)
- `BalanceAfter` (`decimal(18,4)`, NOT NULL, `CHECK (BalanceAfter >= 0)`)
- `ReferenceType` (`nvarchar(32)`, NULL — e.g. `Transfer`, `Manual`, `Reversal`)
- `ReferenceId` (`uniqueidentifier`, NULL — e.g. `WarehouseTransfers.Id`)
- `ReversedMovementId` (`uniqueidentifier`, FK -> `InventoryMovements.Id`, NULL, UNIQUE filtered `WHERE ReversedMovementId IS NOT NULL`)
- `Reason` (`nvarchar(500)`, NULL)
- `PerformedByUserId` (`nvarchar(128)`, NOT NULL)
- `OccurredAtUtc` (`datetime2`, NOT NULL)
- **Indexes:**
  - `IX_InventoryMovements_Warehouse_Product_OccurredAt` on `(WarehouseId, ProductId, OccurredAtUtc DESC)`
  - `IX_InventoryMovements_Reference` on `(ReferenceType, ReferenceId)`

### 1.7 `WarehouseTransfers`
- `Id` (`uniqueidentifier`, PK)
- `TransferNumber` (`nvarchar(32)`, NOT NULL, UNIQUE)
- `SourceWarehouseId` (`uniqueidentifier`, FK -> `Warehouses.Id`, NOT NULL)
- `DestinationWarehouseId` (`uniqueidentifier`, FK -> `Warehouses.Id`, NOT NULL)
- `ProductId` (`uniqueidentifier`, FK -> `Products.Id`, NOT NULL)
- `Quantity` (`decimal(18,4)`, NOT NULL, `CHECK (Quantity > 0)`)
- `Status` (`nvarchar(24)`, NOT NULL — `Pending`, `Completed`, `Cancelled`)
- `Notes` (`nvarchar(500)`, NULL)
- `RequestedByUserId` (`nvarchar(128)`, NOT NULL)
- `CompletedByUserId` (`nvarchar(128)`, NULL)
- `CancelledByUserId` (`nvarchar(128)`, NULL)
- `CreatedAtUtc` (`datetime2`, NOT NULL)
- `CompletedAtUtc`, `CancelledAtUtc` (`datetime2`, NULL)
- `RowVersion` (`rowversion`, NOT NULL)
- **Constraint:** `CHECK (SourceWarehouseId <> DestinationWarehouseId)`

### 1.8 `IdempotencyRecords`
- `Id` (`uniqueidentifier`, PK)
- `IdempotencyKey` (`nvarchar(100)`, NOT NULL)
- `Endpoint` (`nvarchar(150)`, NOT NULL)
- `UserId` (`nvarchar(128)`, NOT NULL)
- `RequestHash` (`nvarchar(64)`, NOT NULL — SHA-256 hex)
- `StatusCode` (`int`, NULL — null while in-flight)
- `ResponseBody` (`nvarchar(max)`, NULL)
- `CreatedAtUtc` (`datetime2`, NOT NULL)
- `ExpiresAtUtc` (`datetime2`, NOT NULL)
- **Constraint:** `UNIQUE (IdempotencyKey, Endpoint, UserId)`

---

## 2. Database Invariants Summary

1. **No negative stock:** `CHECK (OnHandQuantity >= 0)` on `StockBalances` and `CHECK (BalanceAfter >= 0)` on `InventoryMovements`.
2. **No zero-quantity movements:** `CHECK (QuantityDelta <> 0)`.
3. **No self-transfers:** `CHECK (SourceWarehouseId <> DestinationWarehouseId)`.
4. **No duplicate SKUs or Warehouse Codes:** Unique indexes on `Products.Sku` and `Warehouses.Code`.
5. **Single reversal per movement:** Unique filtered index on `InventoryMovements.ReversedMovementId`.
6. **Cascade delete disabled** on all inventory/product/warehouse foreign keys (`DeleteBehavior.Restrict`) to preserve historical audit integrity.
