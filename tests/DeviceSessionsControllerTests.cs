#nullable enable
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Jellyfin.Data.Queries;
using Jellyfin.Database.Implementations.Entities.Security;
using Jellyfin.Plugin.FinityStream;
using MediaBrowser.Controller.Devices;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

public sealed class DeviceSessionsControllerTests
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();

    [Fact]
    public void ListOnlyIncludesOwnersTokensAndNeverExposesSecrets()
    {
        var (controller, devices, _) = Create();
        devices.Items = [CreateDevice(1, _owner, "current-token"), CreateDevice(2, _owner, "remote-token"), CreateDevice(3, _other, "foreign-token")];
        var result = Assert.IsType<OkObjectResult>(controller.GetSessions());
        var sessions = Assert.IsType<UserDeviceSession[]>(result.Value);
        Assert.Equal(2, sessions.Length);
        Assert.Equal(_owner, devices.LastQuery!.UserId);
        Assert.True(sessions[0].IsCurrent);
        Assert.False(sessions[1].IsCurrent);
        var json = JsonSerializer.Serialize(sessions);
        Assert.DoesNotContain("current-token", json);
        Assert.DoesNotContain("remote-token", json);
        Assert.DoesNotContain("foreign-token", json);
        Assert.Contains("\"IsCurrent\":true", json);
    }

    [Fact]
    public async Task RevocationOnlyLogsOutSelectedToken()
    {
        var (controller, devices, sessions) = Create();
        devices.Items = [CreateDevice(1, _owner, "current-token"), CreateDevice(2, _owner, "remote-token")];
        Assert.IsType<NoContentResult>(await controller.RevokeSession("2"));
        Assert.Equal(["remote-token"], sessions.Revoked);
    }

    [Fact]
    public async Task CannotRevokeAnotherUsersTokenEvenIfDeviceQueryLeaksIt()
    {
        var (controller, devices, sessions) = Create();
        devices.Items = [CreateDevice(3, _other, "foreign-token")];
        Assert.IsType<NotFoundResult>(await controller.RevokeSession("3"));
        Assert.Empty(sessions.Revoked);
    }

    [Fact]
    public async Task CurrentSessionRequiresNormalLocalLogout()
    {
        var (controller, devices, sessions) = Create();
        devices.Items = [CreateDevice(1, _owner, "current-token")];
        Assert.IsType<ConflictResult>(await controller.RevokeSession("1"));
        Assert.Empty(sessions.Revoked);
    }

    [Theory]
    [InlineData("", "current-token")]
    [InlineData("invalid", "current-token")]
    [InlineData("00000000-0000-0000-0000-000000000000", "current-token")]
    [InlineData("11111111-1111-1111-1111-111111111111", "")]
    public async Task MissingUserOrTokenIsForbidden(string userId, string token)
    {
        var (controller, devices, sessions) = Create(userId, token);
        Assert.IsType<ForbidResult>(controller.GetSessions());
        Assert.IsType<ForbidResult>(await controller.RevokeSession("2"));
        Assert.Null(devices.LastQuery);
        Assert.Empty(sessions.Revoked);
    }

    private (DeviceSessionsController, DeviceManagerProxy, SessionManagerProxy) Create(string? userId = null, string token = "current-token")
    {
        var devices = DispatchProxy.Create<IDeviceManager, DeviceManagerProxy>();
        var sessions = DispatchProxy.Create<ISessionManager, SessionManagerProxy>();
        var controller = new DeviceSessionsController(devices, sessions)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim("Jellyfin-UserId", userId ?? _owner.ToString()),
                        new Claim("Jellyfin-Token", token)
                    ], "Test"))
                }
            }
        };
        return (controller, (DeviceManagerProxy)(object)devices, (SessionManagerProxy)(object)sessions);
    }

    private static Device CreateDevice(int id, Guid user, string token)
    {
        var device = new Device(user, "FinityStream", "1.0", "Test device", "shared-device-id")
        {
            AccessToken = token,
            DateLastActivity = new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc)
        };
        // Database-generated identity; hydrate the private setter in this fixture.
        typeof(Device).GetProperty(nameof(Device.Id))!.SetValue(device, id);
        return device;
    }
}

public class DeviceManagerProxy : DispatchProxy
{
    public Device[] Items { get; set; } = [];
    public DeviceQuery? LastQuery { get; private set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod?.Name != "GetDevices") { throw new NotSupportedException(); }
        LastQuery = (DeviceQuery)args![0]!;
        return new QueryResult<Device> { Items = Items, TotalRecordCount = Items.Length };
    }
}

public class SessionManagerProxy : DispatchProxy
{
    public List<string> Revoked { get; } = [];
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod?.Name != "Logout" || args![0] is not string token) { throw new NotSupportedException(); }
        Revoked.Add(token);
        return Task.CompletedTask;
    }
}
