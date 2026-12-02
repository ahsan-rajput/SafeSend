using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeSend.Services;

namespace SafeSend.Controllers;

[Authorize]
public class NotificationsController(INotificationService notifications) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return View(await notifications.GetForUserAsync(userId));
    }

    // AJAX GET: current unread count.
    [HttpGet]
    public async Task<IActionResult> UnreadCount()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Json(new { unread = await notifications.GetUnreadCountAsync(userId) });
    }

    // AJAX POST: mark every notification as read.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var updated = await notifications.MarkAllReadAsync(userId);
        return Ok(new { success = true, updated, message = updated == 0 ? "You're all caught up." : "All notifications marked as read." });
    }
}
