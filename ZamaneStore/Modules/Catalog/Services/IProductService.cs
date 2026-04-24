// Modules/Catalog/Services/IProductService.cs
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Modules.Catalog.Services;

public interface IProductService
{
    Task<IEnumerable<Product>> GetAllActiveAsync();
    Task<Product?> GetByIdAsync(int id);
    Task AddProductAsync(Product product);
}