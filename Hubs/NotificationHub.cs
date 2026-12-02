using Microsoft.AspNetCore.SignalR;
using SafeSend.Repositories;
using SafeSend.Services;

namespace SafeSend.Hubs;

// Real-time notifications.
//  - Registered users receive "notification" messages through Clients.User(userId) automatically
//    (the auth cookie identifies the connection).
//  - Any sender (including anonymous ones) can watch a link they just created by proving they hold
//    its manage token; they then receive "linkEvent" messages for that link's group.
public class NotificationHub(IShareLinkRepository links) : Hub
{
    public static string LinkGroup(string publicId) => $"link:{publicId}";

    public async Task<bool> WatchLink(string publicId, string manageToken)
    {
        if (string.IsNullOrWhiteSpace(publicId) || string.IsNullOrWhiteSpace(manageToken)) return false;
        var link = await links.GetByPublicIdAsync(publicId);
        if (link?.ManageTokenHash is null) return false;
        if (!SecureTokens.FixedTimeEquals(SecureTokens.Hash(manageToken), link.ManageTokenHash)) return false;
        await Groups.AddToGroupAsync(Context.ConnectionId, LinkGroup(publicId));
        return true;
    }
}
