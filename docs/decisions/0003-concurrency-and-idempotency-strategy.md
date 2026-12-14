# ADR-0003: Concurrency Control and Idempotency Strategy

- **Status:** Proposed (Phase 0)
- **Date:** 2026-12-14

## Context
Concurrent withdrawals and network retries are the two most common causes of inventory corruption in warehouse APIs.

## Problem
- Two simultaneous withdrawals against 100 units (e.g., 80 and 50) can both read `100` and produce `-30` if unprotected.
- A client retrying a timed-out `POST /api/inventory/stock-out` can accidentally deduct stock twice.

## Decision
1. **Concurrency:** Combine a SQL Server `rowversion` token on `StockBalances` with an atomic conditional update (`WHERE OnHandQuantity >= @qty`) and a database `CHECK (OnHandQuantity >= 0)` constraint inside an explicit SQL Server transaction.
2. **Idempotency:** Require an `Idempotency-Key` header on all stock-mutating endpoints, persisted in `IdempotencyRecords` with a unique index on `(IdempotencyKey, Endpoint, UserId)` and a SHA-256 request payload hash.

## Alternatives Considered
1. **Serializable isolation everywhere:** Higher deadlock risk and lower throughput than targeted row-level guards.
2. **Distributed Redis lock:** Adds external infrastructure not justified in MVP (violates Section 13 strict adoption policy).

## Trade-offs & Consequences
- **Pros:** Zero extra infrastructure beyond SQL Server; provably safe against overselling and duplicate retries; testable with real SQL Server integration tests.
- **Cons:** Clients must send `Idempotency-Key` on mutating inventory endpoints and handle `409 Conflict` responses cleanly.
