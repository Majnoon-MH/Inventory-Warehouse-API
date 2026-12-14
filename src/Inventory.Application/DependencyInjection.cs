using System.Reflection;
using FluentValidation;
using Inventory.Application.Categories;
using Inventory.Application.Idempotency;
using Inventory.Application.Inventory;
using Inventory.Application.Products;
using Inventory.Application.Reports;
using Inventory.Application.Security;
using Inventory.Application.Transfers;
using Inventory.Application.Warehouses;
using Microsoft.Extensions.DependencyInjection;

namespace Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddScoped<IWarehouseAuthorizationService, WarehouseAuthorizationService>();
        services.AddScoped<IIdempotencyService, IdempotencyService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<ITransferService, TransferService>();
        services.AddScoped<IReportService, ReportService>();

        return services;
    }
}
