# Inventory Domain Rules & Transaction Lifecycle

> **Status:** Phase 0 proposal — pending approval before Phase 1 implementation.

## 1. Core Inventory Concepts

| Term | Definition | MVP Inclusion |
|---|---|---|
| **On-Hand Stock** | Physical quantity of a product currently stored in a specific warehouse. | **Must Have** |
| **Reserved Stock** | Quantity allocated to pending orders or outbound transfers not yet dispatched. | **Deferred (Post-MVP)** — omitted from MVP to avoid premature order-allocation complexity. |
| **Available Stock** | Quantity free to be withdrawn or transferred. In MVP (without reservations): `Available Stock = On-Hand Stock`. If reservations are added later: `Available Stock = On-Hand Stock - Reserved Stock`. | **Must Have** |
| **Incoming Stock** | Quantity added to a warehouse via Stock In or inbound leg of a Warehouse Transfer. | **Must Have** |
| **Outgoing Stock** | Quantity removed from a warehouse via Stock Out or outbound leg of a Warehouse Transfer. | **Must Have** |
| **Stock Adjustment** | Explicit positive or negative correction to On-Hand Stock (e.g., physical cycle count discrepancy, damaged goods) requiring a mandatory reason code and elevated role permission. | **Must Have** |
| **Inventory Movement** | Immutable, append-only ledger entry recording every finalized stock change (`ProductId`, `WarehouseId`, `MovementType`, `QuantityDelta`, `UnitOfMeasure`, `ReferenceType`, `ReferenceId`, `Reason`, `PerformedByUserId`, `OccurredAtUtc`). | **Must Have** |
| **Warehouse Transfer** | Structured movement of a product from a Source Warehouse to a Destination Warehouse, generating paired outbound (`-Q`) and inbound (`+Q`) ledger movements linked by a shared `TransferId`. | **Must Have** |
| **Inventory Reversal** | Compensating ledger entry that negates a previously finalized movement without editing or deleting the original record. | **Should Have (MVP-safe design)** |
| **Inventory Reconciliation** | Diagnostic verification comparing `SUM(InventoryMovements.QuantityDelta)` per `(WarehouseId, ProductId)` against `StockBalances.OnHandQuantity` to surface any discrepancy without silently mutating the ledger. | **Must Have (Diagnostic endpoint/service)** |

---

## 2. Authoritative Ledger & Materialized Balance Model

- **`InventoryMovements` (Ledger)** is the **immutable authoritative history** of every stock change. Finalized rows are never updated or deleted.
- **`StockBalances` (Materialized Balance)** stores `(WarehouseId, ProductId, OnHandQuantity, RowVersion, UpdatedAtUtc)` for fast reads and atomic concurrency checks.
- **Invariant:** Every mutation to `StockBalances` MUST occur inside the **same SQL Server transaction** as the corresponding `InventoryMovements` insert(s).
- **Reconciliation invariant:** At rest, for every `(WarehouseId, ProductId)`:
  `StockBalances.OnHandQuantity == SUM(InventoryMovements.QuantityDelta)`

---

## 3. Business Rules

### 3.1 Stock In
- Product must exist and be **Active**.
- Warehouse must exist and be **Active**.
- Quantity must be strictly positive (`> 0`).
- Creates an `InventoryMovement` with `MovementType = StockIn` and `QuantityDelta = +Quantity`.
- Creates or increments `StockBalances.OnHandQuantity` in the same transaction.

### 3.2 Stock Out
- Product and Warehouse must exist and be **Active**.
- Quantity must be strictly positive (`> 0`).
- **Negative inventory prevention:** `OnHandQuantity - Quantity >= 0` is enforced in domain logic, via atomic SQL conditional update, AND via database constraint `CHECK (OnHandQuantity >= 0)`.
- Creates an `InventoryMovement` with `MovementType = StockOut` and `QuantityDelta = -Quantity`.

### 3.3 Stock Adjustment
- Product and Warehouse must exist and be **Active**.
- `QuantityDelta` must be non-zero (`!= 0`).
- A non-empty `Reason` is mandatory.
- Negative adjustments must not push `OnHandQuantity` below `0`.
- Restricted to `Administrator` and `WarehouseManager` (not `InventoryOperator` or `Viewer`).

### 3.4 Warehouse Transfers
- Source Warehouse and Destination Warehouse must both exist, be **Active**, and be **distinct** (`SourceWarehouseId != DestinationWarehouseId`).
- Product must exist and be **Active**.
- Quantity must be strictly positive (`> 0`).
- **Atomic execution:** Completing a transfer executes inside a single SQL Server transaction:
  1. Validates source `OnHandQuantity >= Quantity` and decrements source balance.
  2. Increments (or creates) destination balance.
  3. Inserts two linked `InventoryMovements`:
     - `TransferOut` (`-Quantity`) on Source Warehouse with `ReferenceId = TransferId`.
     - `TransferIn` (`+Quantity`) on Destination Warehouse with `ReferenceId = TransferId`.
  4. Marks `WarehouseTransfer.Status = Completed` with `CompletedAtUtc` and `CompletedByUserId`.
- If any step fails, the entire transaction rolls back.
- **Partial transfers:** Deferred from MVP (each transfer moves one SKU and a full requested quantity).

### 3.5 Transaction Reversal
- Finalized movements are never deleted or edited.
- Reversing a movement inserts a new compensating movement (`MovementType = Reversal`, `QuantityDelta = -Original.QuantityDelta`, `ReversedMovementId = Original.Id`) and updates `StockBalances` in the same transaction.
- A movement can be reversed at most once (enforced by a unique filtered index on `ReversedMovementId`).
- Reversal is rejected if applying it would result in negative stock.

### 3.6 Duplicate Requests (Idempotency)
- Required on: `StockIn`, `StockOut`, `Adjustment`, `CreateTransfer`, `CompleteTransfer`, `Reversal`.
- Client supplies an `Idempotency-Key` header (UUID/string, max 100 chars).
- Server stores `(IdempotencyKey, Endpoint, UserId, RequestHash, StatusCode, ResponseBody, CreatedAtUtc, ExpiresAtUtc)` with a unique constraint on `(IdempotencyKey, Endpoint, UserId)`.
- Same key + same request hash -> returns stored response without re-executing.
- Same key + different request hash -> returns `409 Conflict`.
- Concurrent requests with the same key -> unique constraint catches the race; losing request returns `409 Conflict` (in-progress) or replays once committed.
- Retention window: 24 hours (configurable).

### 3.7 Concurrent Operations
- `StockBalances` uses SQL Server `rowversion` (`byte[]`) as an EF Core concurrency token AND atomic conditional update (`WHERE OnHandQuantity >= @qty`) for withdrawals/transfers.
- If two users simultaneously withdraw 80 and 50 from 100 units, at most one succeeds; the second receives `409 Conflict` (or `422 Unprocessable Entity` for insufficient stock).

### 3.8 Decimal Precision & Units of Measurement
- **Quantities:** `decimal(18, 4)` (supports both whole units like `PCS` and fractional units like `KG`, `L`, `M`).
- **Monetary values (UnitPrice / Cost):** `decimal(18, 2)` — never `float` or `double`.
- **Rounding:** `MidpointRounding.AwayFromZero` where display/valuation rounding is required.
- **Units of Measurement (MVP):** Each product has a single canonical `UnitOfMeasure` (`PCS`, `BOX`, `KG`, `G`, `L`, `M`). Cross-unit conversions are **not** performed in MVP; incompatible units cannot be combined.

### 3.9 Authorization Rules (Inventory Modifications)
- **Administrator:** Full access across all warehouses, users, products, and reports.
- **WarehouseManager:** Manage stock, adjustments, transfers, and reports for **assigned warehouses**; read products.
- **InventoryOperator:** Perform `StockIn`, `StockOut`, and initiate transfers for **assigned warehouses**; cannot perform `Adjustment` or `Reversal`.
- **Viewer:** Read-only access to products, stock, movements, and reports for **assigned warehouses**.
- For transfers, the initiating/completing user must have permission on the **Source Warehouse** (and be authorized for transfer operations).

---

## 4. Warehouse Transfer Lifecycle (MVP)

Selected minimal lifecycle: **`Pending` -> `Completed`** or **`Pending` -> `Cancelled`**.

| Current Status | Allowed Next Status | Effect on Inventory |
|---|---|---|
| *(New)* | `Pending` | Creates transfer request; no stock moved yet. |
| `Pending` | `Completed` | Atomically moves stock from Source to Destination and writes paired ledger entries. |
| `Pending` | `Cancelled` | Records cancellation reason/user; no stock moved. |
| `Completed` | *(None — terminal)* | Any transition attempt returns `409 Conflict`. Corrections require a new reversal/transfer. |
| `Cancelled` | *(None — terminal)* | Any transition attempt returns `409 Conflict`. |

*(Multi-stage `InTransit` / `PartiallyReceived` states are intentionally deferred to post-MVP until physical shipping workflows are required.)*
