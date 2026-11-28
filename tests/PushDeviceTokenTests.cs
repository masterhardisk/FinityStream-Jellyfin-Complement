using Jellyfin.Plugin.FinityStream;
using Xunit;

public sealed class PushDeviceTokenTests
{
    [Fact]
    public void ExistingApnsTokensRemainValidOnlyAsEvenHex()
    {
        Assert.True(PushDeviceToken.IsValid(new string('A', 64), "apns"));
        Assert.False(PushDeviceToken.IsValid(new string('A', 65), "apns"));
        Assert.False(PushDeviceToken.IsValid(new string('A', 202), "apns"));
        Assert.False(PushDeviceToken.IsValid(new string('A', 64) + "\n", "apns"));
    }

    [Fact]
    public void FcmIsOpaqueCaseSensitiveAndBounded()
    {
        Assert.True(PushDeviceToken.IsValid("MiXeD:" + new string('a', 1000), "fcm"));
        Assert.False(PushDeviceToken.IsValid(new string('a', 2049), "fcm"));
        Assert.False(PushDeviceToken.IsValid(new string('a', 64) + " ", "fcm"));
        Assert.False(PushDeviceToken.IsValid(new string('a', 64) + "\n", "fcm"));
        Assert.False(PushDeviceToken.IsValid(new string('a', 64), "other"));
        Assert.False(PushDeviceToken.IsValid(null, "fcm"));
    }
    [Fact]
    public void FirebaseInstallationIdsRequireTheirOwnTargetKind()
    {
        const string fid = "cAb_9-Ab_9-Ab_9-Ab_9-X";
        Assert.Equal(22, fid.Length);
        Assert.True(PushDeviceToken.IsValid(fid, "fcm", "fid"));
        Assert.False(PushDeviceToken.IsValid(fid, "fcm"));
        Assert.False(PushDeviceToken.IsValid(new string('a', 64), "apns", "fid"));
    }
}
