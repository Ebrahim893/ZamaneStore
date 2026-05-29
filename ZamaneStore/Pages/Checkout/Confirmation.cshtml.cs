using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Infrastructure.Services;
using ZamaneStore.Modules.Analytics.Models;
using ZamaneStore.Modules.Analytics.Services;
using ZamaneStore.Modules.Orders.Models;

namespace ZamaneStore.Pages.Checkout;

public class ConfirmationModel : PageModel
{
    public string WhatsAppUrl { get; private set; } = "";
    private readonly AppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private readonly NtfyService _ntfy;


    public ConfirmationModel(AppDbContext db, IAnalyticsService analytics, NtfyService ntfy)
    {
        _db = db;
        _analytics = analytics;
        _ntfy = ntfy;

    }

    public Modules.Orders.Models.Order Order { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(Guid token)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.PromoCode)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.ConfirmationToken == token);

        if (order is null) return NotFound();
        Order = order;

        var phoneNumber = "201278073897";
        var message = $"Hi! My order #{order.Id} has been placed. I'd like to track it.";
        WhatsAppUrl = $"https://wa.me/{phoneNumber}?text={System.Net.WebUtility.UrlEncode(message)}";

        // غير المفتاح عشان يتطابق
        var checkoutKey = TempData["CheckoutKey_" + token] as string;
        if (!string.IsNullOrEmpty(checkoutKey))
        {
            var sessionId = AnalyticsService.ResolveSessionId(HttpContext);
            await _analytics.TrackEventAsync(new AnalyticsEvent
            {
                IdempotencyKey = checkoutKey,
                SessionId = sessionId,
                EventType = AnalyticsEventType.CheckoutCompleted,
                Path = "/Checkout/Confirmation",
                PageName = "Order Confirmation",
                Timestamp = DateTime.UtcNow,
                OrderId = order.Id,
                OrderValue = order.TotalAmount
            });
        }

        _ = Task.Run(() => _ntfy.SendOrderNotificationAsync(order));
        return Page();
    }
}
