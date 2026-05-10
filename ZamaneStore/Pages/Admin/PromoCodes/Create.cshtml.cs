using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using ZamaneStore.Data;
using ZamaneStore.Modules.Orders.Models;
using Microsoft.EntityFrameworkCore;


namespace ZamaneStore.Pages.Admin.PromoCodes;

[Authorize]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    public CreateModel(AppDbContext db) => _db = db;

    [BindProperty]
    public PromoInput Input { get; set; } = new();

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        // تحقق إن الكود مش موجود قبل كده
        var exists = await _db.PromoCodes
            .AnyAsync(p => p.Code.ToUpper() == Input.Code.ToUpper().Trim());

        if (exists)
        {
            ModelState.AddModelError("Input.Code", "This promo code already exists.");
            return Page();
        }

        var promo = new PromoCode
        {
            Code = Input.Code.ToUpper().Trim(),
            DiscountType = Input.DiscountType,
            DiscountValue = Input.DiscountValue,
            MinOrderAmount = Input.MinOrderAmount,
            MaxUses = Input.MaxUses == 0 ? null : Input.MaxUses,
            ExpiresAt = Input.ExpiresAt,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.PromoCodes.Add(promo);
        await _db.SaveChangesAsync();

        TempData["PromoMsg"] = $"Promo code '{promo.Code}' created successfully!";
        return RedirectToPage("Index");
    }
}

public class PromoInput
{
    [Required]
    [MaxLength(50)]
    [Display(Name = "Code")]
    public string Code { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Discount Type")]
    public DiscountType DiscountType { get; set; }

    [Required]
    [Range(0.01, 100000)]
    [Display(Name = "Discount Value")]
    public decimal DiscountValue { get; set; }

    [Range(0, 100000)]
    [Display(Name = "Minimum Order Amount (EGP)")]
    public decimal MinOrderAmount { get; set; } = 0;

    [Range(0, 100000)]
    [Display(Name = "Max Uses (0 = unlimited)")]
    public int? MaxUses { get; set; }

    [Display(Name = "Expiry Date")]
    public DateTime? ExpiresAt { get; set; }
}