using Jellyfin.Plugin.FinityStream;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using Xunit;

public sealed class LibraryNotificationPolicyTests
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void OnlyAvailableMoviesCreateVisibleAlerts(bool placeholder, bool virtualItem, bool expected)
    {
        var movie = new Movie { Path = "/movies/Film/Film.mkv", IsPlaceHolder = placeholder, IsVirtualItem = virtualItem };
        Assert.Equal(expected, LibraryNotificationPolicy.ShouldNotify(movie, true));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void DisabledMovieNotificationsStayDisabled(bool placeholder, bool virtualItem)
    {
        var movie = new Movie { Path = "/movies/Film/Film.mkv", IsPlaceHolder = placeholder, IsVirtualItem = virtualItem };
        Assert.False(LibraryNotificationPolicy.ShouldNotify(movie, false));
    }

    [Fact]
    public void TrailerOnlyMovieWithMetadataStaysSilent()
    {
        var movie = new Movie
        {
            Name = "Narnia", ProductionYear = 2027, IsPlaceHolder = true,
            Path = "/movies/Narnia (2027)/trailers/Official.mp4",
        };
        movie.ProviderIds["TrailerOnly"] = "1";
        movie.ProviderIds["Tmdb"] = "12345";
        Assert.False(LibraryNotificationPolicy.ShouldNotify(movie, true));
    }

    [Fact]
    public void MovieBecomingUnavailableAfterEnqueueIsSilenced()
    {
        var movie = new Movie { Path = "/movies/Film/Film.mkv" };
        var queuedNotify = LibraryNotificationPolicy.ShouldNotify(movie, true);
        Assert.True(queuedNotify);
        movie.IsPlaceHolder = true;
        Assert.False(LibraryNotificationPolicy.ShouldNotify(movie, queuedNotify));
    }

    [Fact]
    public void FullMovieArrivalIsEligibleForVisibleAlert()
    {
        Assert.False(LibraryNotificationPolicy.ShouldNotify(new Movie { IsPlaceHolder = true }, true));
        Assert.True(LibraryNotificationPolicy.ShouldNotify(new Movie { Path = "/movies/Narnia/Narnia.mkv" }, true));
    }

    [Fact]
    public void SilentQueuedEventIsNeverPromotedToVisible()
    {
        var movie = new Movie { IsPlaceHolder = true };
        var queuedNotify = LibraryNotificationPolicy.ShouldNotify(movie, true);
        movie.IsPlaceHolder = false;
        Assert.False(LibraryNotificationPolicy.ShouldNotify(movie, queuedNotify));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EpisodePreferenceIsPreservedAndUnverifiedSeriesStaySilent(bool requested)
    {
        Assert.Equal(requested, LibraryNotificationPolicy.ShouldNotify(new Episode { Path = "/tv/Show/S01E01.mkv" }, requested));
        Assert.False(LibraryNotificationPolicy.ShouldNotify(new Series(), requested));
    }
}
