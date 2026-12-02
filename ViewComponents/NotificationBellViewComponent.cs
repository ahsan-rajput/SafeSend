using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SafeSend.Services;

namespace SafeSend.ViewComponents;

// Navigation link to the notifications page with the unread count (cached).
public class NotificationBellViewComponent(INotificationService notifications) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        var count = userId is null ? 0 : await notifications.GetUnreadCountAsync(userId);
        return View(count);
    }
}
