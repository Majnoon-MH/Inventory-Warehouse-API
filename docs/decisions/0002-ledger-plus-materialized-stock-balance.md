# ADR-0002: Append-Only Inventory Ledger + Materialized Stock Balances

- **Status:** Proposed (Phase 0)
- **Date:** 2026-12-14

## Context
Overwriting a single `Quantity` column loses audit history, makes debugging discrepancies impossible, and fails basic warehouse accountability requirements.

## Problem
Computing current stock by running `SUM(QuantityDelta)` over millions of ledger rows on every read or withdrawal is slow and makes row-level concurrency locking awkward.

## Decision
Maintain **both** tables in the same SQL Server transaction:
1. `InventoryMovements`: Append-only, immutable authoritative history of every stock change.
2. `StockBalances`: Materialized `(WarehouseId, ProductId, OnHandQuantity, RowVersion)` row updated atomically alongside every ledger insert.
3. Provide a **Reconciliation diagnostic** that compares `SUM(InventoryMovements.QuantityDelta)` against `StockBalances.OnHandQuantity` without silently altering the ledger.

## Alternatives Considered
1. **Balance column only:** Rejected — destroys auditability.
2. **Ledger-only (no materialized balance):** Rejected — poor concurrency ergonomics for atomic `OnHandQuantity >= @qty` guards and slower stock queries.

## Trade-offs & Consequences
- **Pros:** Fast stock reads, strong row-level concurrency control, complete immutable audit trail, and verifiable consistency via reconciliation.
- **Cons:** Every mutation must update both tables in one transaction; requires discipline and integration tests to verify the invariant.
