using System.ComponentModel.DataAnnotations.Schema;
using ZamaneStore.Modules.Catalog.Models;

namespace ZamaneStore.Modules.Orders.Models;

public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    // Snapshot price at time of order (price may change later)
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal LineTotal => UnitPrice * Quantity;
}