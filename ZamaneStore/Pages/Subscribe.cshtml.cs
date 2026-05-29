using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ZamaneStore.Data;
using ZamaneStore.Modules.Subscribers.Models;

namespace ZamaneStore.Pages;

[IgnoreAntiforgeryToken]
public class SubscribeModel : PageModel
{
    private readonly AppDbContext _db;

    public SubscribeModel(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> OnPostAsync([FromBody] SubscribeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Email))
            return BadRequest(new { message = "Email is required." });

        var email = request.Email.Trim().ToLower();

        var exists = await _db.Subscribers.AnyAsync(s => s.Email == email);
        if (exists)
            return new ObjectResult(new { message = "Already subscribed." }) { StatusCode = 409 };

        _db.Subscribers.Add(new Subscriber { Email = email });
        await _db.SaveChangesAsync();

        return new OkObjectResult(new { message = "Subscribed!" });
    }

    public record SubscribeRequest(string Email);
}