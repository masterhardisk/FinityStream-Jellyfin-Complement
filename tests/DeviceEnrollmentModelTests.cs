extern alias Plugin;

using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using DeviceRegistration = Plugin::Jellyfin.Plugin.FinityStream.DeviceEnrollmentController.DeviceRegistration;

public sealed class DeviceEnrollmentModelTests
{
    [Fact]
    public void LegacyAppleRegistrationPassesMvcValidation()
    {
        var json = JsonSerializer.Serialize(new { token = new string('a', 64), silent_only = false });
        var model = JsonSerializer.Deserialize<DeviceRegistration>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(model);
        Assert.Equal("apns", model.Provider);
        Assert.Equal("token", model.Target);
        Assert.True(Validate(model).IsValid);
    }

    [Theory]
    [InlineData("fcm", "token", "MiXeD:abcdefghijklmnopqrstuvwxyz0123456789")]
    [InlineData("fcm", "fid", "cAb_9-Ab_9-Ab_9-Ab_9-X")]
    public void FirebaseRegistrationPassesMvcValidation(string provider, string target, string token)
    {
        Assert.True(Validate(new DeviceRegistration(token, false, provider, target)).IsValid);
    }

    [Theory]
    [InlineData(null, "token")]
    [InlineData("apns", null)]
    [InlineData("", "token")]
    [InlineData("apns", "")]
    [InlineData("unknown", "token")]
    public void InvalidProviderOrTargetProducesValidationErrors(string provider, string target)
    {
        Assert.False(Validate(new DeviceRegistration(new string('a', 64), false, provider, target)).IsValid);
    }

    private static ModelStateDictionary Validate(DeviceRegistration model)
    {
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddMvcCore().AddDataAnnotations();
        using var services = collection.BuildServiceProvider();
        var context = new ActionContext(
            new DefaultHttpContext { RequestServices = services },
            new RouteData(), new ActionDescriptor(), new ModelStateDictionary());

        // Exercise the same record metadata validation that runs before the controller action.
        services.GetRequiredService<IObjectModelValidator>().Validate(context, null, string.Empty, model);
        return context.ModelState;
    }
}
