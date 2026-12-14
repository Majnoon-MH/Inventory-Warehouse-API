namespace Inventory.Application.Security;

public static class Roles
{
    public const string Administrator = "Administrator";
    public const string WarehouseManager = "WarehouseManager";
    public const string InventoryOperator = "InventoryOperator";
    public const string Viewer = "Viewer";
}

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string WarehouseManagement = "WarehouseManagement";
    public const string InventoryOperations = "InventoryOperations";
    public const string ReadAccess = "ReadAccess";
}
