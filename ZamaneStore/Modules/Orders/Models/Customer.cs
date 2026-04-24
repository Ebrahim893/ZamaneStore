using System.ComponentModel.DataAnnotations;

namespace ZamaneStore.Modules.Orders.Models;

public class Customer
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    // WhatsApp number — store as string to support +20 prefix, formatting
    [Required, MaxLength(20)]
    public string WhatsApp { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Governorate { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? PostalCode { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}