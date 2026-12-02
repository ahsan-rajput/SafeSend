using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SafeSend.Repositories;
using SafeSend.Services;

namespace SafeSend.Controllers;

[Authorize]
public class DashboardController(
    IShareLinkRepository repository,
    IShareLinkSummaryRepository summaryRepository,
    IMemoryCache cache) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var links = await repository.GetByOwnerAsync(userId);
        return View(links);
    }

    // AJAX GET: refreshes the dashboard data without a full page reload.
    [HttpGet]
    public async Task<IActionResult> Refresh()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var links = await repository.GetByOwnerAsync(userId);
        var summary = await summaryRepository.GetSummaryAsync(userId);
        var now = DateTime.UtcNow;
        return Json(new
        {
            summary,
            links = links.Select(x => new
            {
                x.Id,
                x.Label,
                created = x.CreatedAtUtc.ToLocalTime().ToString("dd MMM yyyy"),
                expires = x.ExpiresAtUtc.ToLocalTime().ToString("dd MMM yyyy"),
                status = x.StatusAt(now)
            })
        });
    }

    // AJAX POST: a user can revoke only their own link.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Revoke(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var revoked = await repository.RevokeAsync(id, userId);
        if (!revoked) return NotFound(new { success = false, message = "The link could not be found or was already revoked." });
        CacheKeys.InvalidateUser(cache, userId);
        return Ok(new { success = true, message = "Link revoked. Its encrypted content has been deleted." });
    }
}
