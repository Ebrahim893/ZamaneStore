using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ZamaneStore.Services;

namespace ZamaneStore.Pages.Admin;

[Authorize]
public class UmamiApiModel : PageModel
{
    private readonly UmamiService _umami;
    public UmamiApiModel(UmamiService umami) => _umami = umami;

    public async Task<IActionResult> OnGetAsync(string view = "summary", string period = "0day")
    {
        try
        {
            switch (view)
            {
                case "live":
                    return new JsonResult(new { active = await _umami.GetActiveAsync() });
                case "summary":
                    return new JsonResult(await _umami.GetSummaryAsync(period));
                case "path":
                case "region":
                case "os":
                case "browser":
                case "device":
                case "referrer":
                    var type = view == "region" ? "country" : view;   // الدول بدل المناطق
                    return new JsonResult(new { items = await _umami.GetMetricsAsync(type, period) });
               
                default:
                    return BadRequest();
            }
        }
        catch (Exception ex)
        {
            return StatusCode(502, ex.GetType().Name + ": " + ex.Message);
        }
    }
}