# System Diagrams — Architecture, ERD, and Transfer Flow

## 1. Clean Architecture Layer Diagram

```mermaid
flowchart TB
    Client["Client / React Frontend / Swagger"]
    Keycloak["Keycloak (OIDC / JWT)"]
    API["Inventory.Api\nControllers, ProblemDetails, Serilog, HealthChecks"]
    App["Inventory.Application\nServices, DTOs, FluentValidation, IAppDbContext"]
    Domain["Inventory.Domain\nEntities, Domain Rules, Enums, Exceptions"]
    Infra["Inventory.Infrastructure\nEF Core AppDbContext, Migrations, Auth Handlers"]
    DB[("SQL Server 2022")]

    Client -->|"JWT Bearer"| API
    Client -.->|"OIDC Login"| Keycloak
    API -.->|"JWKS / Issuer Validation"| Keycloak
    API --> App
    API --> Infra
    App --> Domain
    Infra --> App
    Infra --> Domain
    Infra --> DB
```

## 2. Initial Entity-Relationship Diagram (ERD)

```mermaid
erDiagram
    Categories ||--o{ Products : classifies
    Products ||--o{ StockBalances : tracked_in
    Warehouses ||--o{ StockBalances : holds
    Products ||--o{ InventoryMovements : recorded_for
    Warehouses ||--o{ InventoryMovements : occurs_at
    InventoryMovements ||--o| InventoryMovements : reverses
    Products ||--o{ WarehouseTransfers : transferred_product
    Warehouses ||--o{ WarehouseTransfers : source_warehouse
    Warehouses ||--o{ WarehouseTransfers : destination_warehouse
    Warehouses ||--o{ UserWarehouseAccess : scoped_to

    Categories {
        uniqueidentifier Id PK
        nvarchar Name UK
        bit IsActive
    }
    Products {
        uniqueidentifier Id PK
        nvarchar Sku UK
        nvarchar Barcode UK
        nvarchar Name
        uniqueidentifier CategoryId FK
        nvarchar UnitOfMeasure
        decimal UnitPrice
        decimal MinimumStockThreshold
        bit IsActive
    }
    Warehouses {
        uniqueidentifier Id PK
        nvarchar Code UK
        nvarchar Name
        nvarchar City
        nvarchar Country
        bit IsActive
    }
    UserWarehouseAccess {
        uniqueidentifier Id PK
        nvarchar UserId
        uniqueidentifier WarehouseId FK
    }
    StockBalances {
        uniqueidentifier Id PK
        uniqueidentifier WarehouseId FK
        uniqueidentifier ProductId FK
        decimal OnHandQuantity
        rowversion RowVersion
    }
    InventoryMovements {
        uniqueidentifier Id PK
        uniqueidentifier WarehouseId FK
        uniqueidentifier ProductId FK
        nvarchar MovementType
        decimal QuantityDelta
        decimal BalanceAfter
        nvarchar ReferenceType
        uniqueidentifier ReferenceId
        uniqueidentifier ReversedMovementId FK
        nvarchar PerformedByUserId
        datetime2 OccurredAtUtc
    }
    WarehouseTransfers {
        uniqueidentifier Id PK
        nvarchar TransferNumber UK
        uniqueidentifier SourceWarehouseId FK
        uniqueidentifier DestinationWarehouseId FK
        uniqueidentifier ProductId FK
        decimal Quantity
        nvarchar Status
        rowversion RowVersion
    }
    IdempotencyRecords {
        uniqueidentifier Id PK
        nvarchar IdempotencyKey
        nvarchar Endpoint
        nvarchar UserId
        nvarchar RequestHash
        int StatusCode
        nvarchar ResponseBody
        datetime2 ExpiresAtUtc
    }
```

## 3. Atomic Warehouse Transfer Flow

```mermaid
sequenceDiagram
    participant C as Client
    participant API as Inventory.Api
    participant Svc as TransferService
    participant DB as SQL Server

    C->>API: POST /api/transfers/{id}/complete (Idempotency-Key, JWT)
    API->>API: Validate JWT, Role & Source Warehouse Access
    API->>Svc: CompleteTransferAsync(transferId, idempotencyKey, userId)
    Svc->>DB: BEGIN TRANSACTION
    Svc->>DB: Check/Insert IdempotencyRecord
    Svc->>DB: Load Pending Transfer (check status & RowVersion)
    Svc->>DB: Conditional UPDATE Source StockBalance (OnHand >= Qty)
    alt Insufficient stock or concurrent conflict
        Svc->>DB: ROLLBACK TRANSACTION
        Svc-->>API: 409 Conflict / 422 Unprocessable Entity
    else Source decremented
        Svc->>DB: Upsert/Increment Destination StockBalance
        Svc->>DB: INSERT InventoryMovement (TransferOut, -Qty)
        Svc->>DB: INSERT InventoryMovement (TransferIn, +Qty)
        Svc->>DB: UPDATE WarehouseTransfer Status = Completed
        Svc->>DB: Save IdempotencyRecord Response
        Svc->>DB: COMMIT TRANSACTION
        Svc-->>API: 200 OK (TransferResult)
    end
```
