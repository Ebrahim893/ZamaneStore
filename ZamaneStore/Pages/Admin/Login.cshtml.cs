using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZamaneStore.Pages.Admin;

/// <summary>
/// Simple cookie-based admin login.
/// Credentials are read from appsettings.json → AdminCredentials.
/// For production, replace with a hashed password check.
/// </summary>
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly IConfiguration _config;
    public LoginModel(IConfiguration config) => _config = config;

    [BindProperty]
    public LoginInput Input { get; set; } = new();

    public string? ErrorMessage { get; private set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        if (!ModelState.IsValid) return Page();

        var cfgUser = _config["AdminCredentials:Username"];
        var cfgPass = _config["AdminCredentials:Password"];

        if (Input.Username != cfgUser || Input.Password != cfgPass)
        {
            ErrorMessage = "Invalid username or password.";
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, Input.Username),
            new(ClaimTypes.Role, "Admin")
        };

        var identity = new ClaimsIdentity(claims, "ZamaneAdminCookies");
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync("ZamaneAdminCookies", principal,
            new AuthenticationProperties { IsPersistent = Input.RememberMe });

        return LocalRedirect(returnUrl ?? "/Admin/Dashboard");
    }
}

public class LoginInput
{
    [Required] public string Username { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
}
