using System.ComponentModel.DataAnnotations;

namespace ZamaneStore.Modules.Orders.Models;

/// <summary>
/// Represents a guest customer collected at checkout.
/// No account/login is required — data is captured per order flow.
/// A single physical customer may appear multiple times if they
/// check out multiple times without logging in.
/// </summary>
public class Customer
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// WhatsApp number used for order updates and delivery coordination.
    /// Stored as a string to preserve the +20 country prefix and any
    /// formatting entered by the customer.
    /// </summary>
    [Required(ErrorMessage = "WhatsApp number is required.")]
    [MaxLength(20, ErrorMessage = "WhatsApp number cannot exceed 20 characters.")]
    [Phone(ErrorMessage = "Please enter a valid phone number.")]
    [Display(Name = "WhatsApp Number")]
    public string WhatsApp { get; set; } = string.Empty;

    [Required(ErrorMessage = "Governorate is required.")]
    [MaxLength(100, ErrorMessage = "Governorate cannot exceed 100 characters.")]
    public string Governorate { get; set; } = string.Empty;

    [Required(ErrorMessage = "Address is required.")]
    [MaxLength(500, ErrorMessage = "Address cannot exceed 500 characters.")]
    [Display(Name = "Delivery Address")]
    public string Address { get; set; } = string.Empty;

    [MaxLength(10, ErrorMessage = "Postal code cannot exceed 10 characters.")]
    [Display(Name = "Postal Code")]
    public string? PostalCode { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ────────────────────────────────────────────────────────
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}

