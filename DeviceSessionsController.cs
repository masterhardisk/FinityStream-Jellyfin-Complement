using System.Globalization;
using System.Text.Json.Serialization;
using Jellyfin.Data.Queries;
using MediaBrowser.Controller.Devices;
using MediaBrowser.Controller.Session;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.FinityStream;

[ApiController]
[Authorize]
[Route("FinityStream/Devices")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeviceSessionsController : ControllerBase
{
    private readonly IDeviceManager _devices;
    private readonly ISessionManager _sessions;

    public DeviceSessionsController(IDeviceManager devices, ISessionManager sessions)
    {
        _devices = devices;
        _sessions = sessions;
    }

    [HttpGet]
    public IActionResult GetSessions()
    {
        if (!TryGetUser(out var userId, out var token)) { return Forbid(); }
        var devices = _devices.GetDevices(new DeviceQuery { UserId = userId });
        return Ok(devices.Items
            .Where(device => device.UserId == userId)
            .Select(device => new UserDeviceSession(
                device.Id.ToString(CultureInfo.InvariantCulture),
                device.DeviceName,
                $"{device.AppName} {device.AppVersion}".Trim(),
                DateTime.SpecifyKind(device.DateLastActivity, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture),
                string.Equals(device.AccessToken, token, StringComparison.Ordinal)))
            .ToArray());
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> RevokeSession(string id)
    {
        if (!TryGetUser(out var userId, out var token)) { return Forbid(); }
        // Query and check ownership on the server. Never accept a caller-supplied
        // user id or return access tokens to the client, including administrators.
        var devices = _devices.GetDevices(new DeviceQuery { UserId = userId });
        var device = devices.Items.FirstOrDefault(device =>
            device.UserId == userId && device.Id.ToString(CultureInfo.InvariantCulture) == id);
        if (device is null) { return NotFound(); }
        // The local client must run its normal playback/push cleanup on sign-out.
        if (string.Equals(device.AccessToken, token, StringComparison.Ordinal)) { return Conflict(); }
        await _sessions.Logout(device.AccessToken).ConfigureAwait(false);
        return NoContent();
    }

    private bool TryGetUser(out Guid userId, out string token)
    {
        token = User.FindFirst("Jellyfin-Token")?.Value ?? string.Empty;
        return Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out userId)
            && userId != Guid.Empty && !string.IsNullOrEmpty(token);
    }
}

public sealed record UserDeviceSession(
    [property: JsonPropertyName("Id")] string Id,
    [property: JsonPropertyName("Name")] string Name,
    [property: JsonPropertyName("Client")] string Client,
    [property: JsonPropertyName("LastActivity")] string LastActivity,
    [property: JsonPropertyName("IsCurrent")] bool IsCurrent);
