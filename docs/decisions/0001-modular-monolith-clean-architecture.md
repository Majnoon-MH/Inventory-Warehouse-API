# ADR-0001: Clean Architecture Modular Monolith without Generic Repositories or MediatR

- **Status:** Proposed (Phase 0)
- **Date:** 2026-12-14

## Context
The Inventory & Warehouse Management System requires strict transactional integrity, clear domain boundaries, testability, and maintainability for portfolio review and technical interviews.

## Problem
Many .NET projects either put business logic directly inside controllers or over-abstract EF Core behind generic repositories, Unit-of-Work wrappers, MediatR pipelines, and microservices, making simple transactional flows harder to trace and explain.

## Decision
Use a 4-project **Clean Architecture Modular Monolith** (`Domain`, `Application`, `Infrastructure`, `Api`):
- Application services depend on a focused `IAppDbContext` interface implemented by EF Core `AppDbContext`.
- No Generic Repository, no custom Unit of Work wrapper, no MediatR, no Event Sourcing, and no microservices.

## Alternatives Considered
1. **Controller + DbContext (Transaction Script):** Fast initially, but mixes HTTP, authorization, and domain rules; hard to unit-test.
2. **Full CQRS + MediatR + Generic Repository:** Adds significant indirection without a concrete scaling or read/write separation need.
3. **Microservices:** Introduces distributed transactions across transfers and balances, dramatically increasing failure modes.

## Trade-offs & Consequences
- **Pros:** Easy to explain in interviews, native SQL Server ACID transactions, minimal boilerplate, clean dependency boundaries.
- **Cons:** Application layer depends on `Microsoft.EntityFrameworkCore` abstractions (`DbSet<T>`) via `IAppDbContext`—an intentional, pragmatic trade-off in .NET.
