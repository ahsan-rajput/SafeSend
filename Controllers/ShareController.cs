using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using SafeSend.Models;
using SafeSend.Repositories;
using SafeSend.Services;

namespace SafeSend.Controllers;

public class ShareController(
    IShareLinkRepository repository,
    INotificationService notifications,
    IMemoryCache cache,
    IConfiguration configuration) : Controller
{
    // Session keys (sender preferences + per-session activity).
    public const string SessionPresetKey = "Create.PresetHours";
    public const string SessionOneTimeKey = "Create.OneTime";
    public const string SessionCountKey = "Create.Count";
    public const string SessionLinksKey = "Create.PublicIds";

    private int MaxPayloadBytes => configuration.GetValue("SafeSend:MaxPayloadBytes", 6 * 1024 * 1024);
    private int MaxExpiryDays => configuration.GetValue("SafeSend:MaxExpiryDays", 30);

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["PresetHours"] = HttpContext.Session.GetInt32(SessionPresetKey) ?? 24;
        ViewData["OneTime"] = HttpContext.Session.GetString(SessionOneTimeKey) ?? "true";
        ViewData["MaxFileBytes"] = MaxPayloadBytes - 64 * 1024; // leave room for the encrypted header
        return View();
    }

    // AJAX POST: receives ONLY ciphertext produced in the browser (AES-GCM). The key never reaches the server.
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("create")]
    public async Task<IActionResult> CreateAjax(CreateShareLinkViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage).Where(e => !string.IsNullOrWhiteSpace(e)).ToArray();
            return BadRequest(new { success = false, message = errors.FirstOrDefault() ?? "Please check the form." });
        }

        DateTime expiryUtc;
        if (!string.IsNullOrWhiteSpace(model.ExpiresAtUtc) &&
            DateTime.TryParse(model.ExpiresAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
            expiryUtc = parsed;
        else
            expiryUtc = DateTime.SpecifyKind(model.ExpiresAtLocal, DateTimeKind.Local).ToUniversalTime();

        if (expiryUtc <= DateTime.UtcNow)
            return BadRequest(new { success = false, message = "Choose an expiry time in the future." });
        if (expiryUtc > DateTime.UtcNow.AddDays(MaxExpiryDays))
            return BadRequest(new { success = false, message = $"Links can stay active for at most {MaxExpiryDays} days." });

        if (!SecureTokens.IsBase64(model.Iv, 12, 12, out _))
            return BadRequest(new { success = false, message = "Invalid encryption data (IV)." });
        if (!SecureTokens.IsBase64(model.KeyCheck, 32, 32, out _))
            return BadRequest(new { success = false, message = "Invalid encryption data (key check)." });
        if (!SecureTokens.IsBase64(model.CipherText, null, MaxPayloadBytes, out _))
            return BadRequest(new { success = false, message = $"The encrypted content is invalid or larger than {MaxPayloadBytes / (1024 * 1024)} MB." });

        var ownerId = User.Identity?.IsAuthenticated == true
            ? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ShareLink.AnonymousOwner
            : ShareLink.AnonymousOwner;

        var manageToken = SecureTokens.Create(32);
        var link = new ShareLink
        {
            OwnerId = ownerId,
            Label = model.Label.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = expiryUtc,
            IsRevoked = false,
            PublicId = SecureTokens.Create(16),
            CipherText = model.CipherText,
            Iv = model.Iv,
            KeyCheck = model.KeyCheck,
            ManageTokenHash = SecureTokens.Hash(manageToken),
            OneTimeView = model.OneTimeAccess
        };

        var id = await repository.CreateAsync(link);
        CacheKeys.InvalidateUser(cache, ownerId);

        // Session: remember preferences and count links created in this browser session.
        if (model.PresetHours is > 0 and <= 24 * 30) HttpContext.Session.SetInt32(SessionPresetKey, model.PresetHours.Value);
        HttpContext.Session.SetString(SessionOneTimeKey, model.OneTimeAccess ? "true" : "false");
        var count = (HttpContext.Session.GetInt32(SessionCountKey) ?? 0) + 1;
        HttpContext.Session.SetInt32(SessionCountKey, count);
        var created = ReadSessionLinks();
        created.Add(link.PublicId!);
        HttpContext.Session.SetString(SessionLinksKey, JsonSerializer.Serialize(created.TakeLast(20).ToList()));

        return Ok(new
        {
            success = true,
            id,
            publicId = link.PublicId,
            manageToken,
            path = $"/s/{link.PublicId}",
            expiresAt = expiryUtc.ToString("O"),
            oneTime = link.OneTimeView,
            sessionCount = count,
            message = "Your secure link is ready. Copy it now: the key is never stored on our server."
        });
    }

    private List<string> ReadSessionLinks()
    {
        var json = HttpContext.Session.GetString(SessionLinksKey);
        if (string.IsNullOrEmpty(json)) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    // Receiver page. Viewing this page does NOT consume the link; the receiver must press "Reveal".
    [HttpGet("s/{id}")]
    public async Task<IActionResult> ViewLink(string id)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var link = await repository.GetByPublicIdAsync(id);
        var available = link is not null && link.IsAvailable(DateTime.UtcNow);
        ViewData["ShareId"] = id;
        ViewData["Available"] = available;
        ViewData["Label"] = available ? link!.Label : null;
        ViewData["OneTime"] = available && link!.OneTimeView;
        ViewData["ExpiresAt"] = available ? link!.ExpiresAtUtc.ToString("O") : null;
        if (!available) Response.StatusCode = StatusCodes.Status410Gone;
        return View("ViewLink");
    }

    // AJAX POST: returns the ciphertext once and burns one-time links atomically.
    [HttpPost("s/{id}/open"), ValidateAntiForgeryToken, EnableRateLimiting("open")]
    public async Task<IActionResult> Open(string id, OpenShareRequest request)
    {
        Response.Headers.CacheControl = "no-store";
        var now = DateTime.UtcNow;
        var link = await repository.GetByPublicIdAsync(id);
        if (link is null || !link.IsAvailable(now))
            return StatusCode(StatusCodes.Status410Gone, new { success = false, message = "This link has expired or was already viewed." });

        // Reject an incomplete/incorrect key BEFORE burning the view.
        if (!SecureTokens.FixedTimeEquals(request.KeyCheck, link.KeyCheck))
            return BadRequest(new { success = false, message = "This link is incomplete or the key is wrong. Ask the sender to share the full link." });

        var cipherText = link.CipherText!;
        var iv = link.Iv!;

        if (link.OneTimeView)
        {
            if (!await repository.TryConsumeOneTimeAsync(link.Id, now))
                return StatusCode(StatusCodes.Status410Gone, new { success = false, message = "This link has expired or was already viewed." });
            link.IsConsumed = true;
            link.ViewCount += 1;
            link.FirstViewedAtUtc = now;
            if (link.OwnerId == ShareLink.AnonymousOwner)
                await repository.DeleteByIdAsync(link.Id); // nothing left to keep for anonymous senders
        }
        else
        {
            if (!await repository.RecordViewAsync(link.Id, now))
                return StatusCode(StatusCodes.Status410Gone, new { success = false, message = "This link has expired or was already viewed." });
            link.ViewCount += 1;
            link.FirstViewedAtUtc ??= now;
        }

        CacheKeys.InvalidateUser(cache, link.OwnerId);
        await notifications.NotifyLinkOpenedAsync(link);

        return Ok(new { success = true, cipherText, iv, oneTime = link.OneTimeView });
    }
}
