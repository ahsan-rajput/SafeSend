using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SafeSend.Repositories;

namespace SafeSend.ViewComponents;

// Renders the three dashboard stat cards (total / active / expired-or-revoked).
public class DashboardStatsViewComponent(IShareLinkSummaryRepository summaryRepository) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var summary = userId is null
            ? new ShareLinkSummary(0, 0, 0)
            : await summaryRepository.GetSummaryAsync(userId);
        return View(summary);
    }
}
