#nullable enable
using System.Reflection;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.FinityStream;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Xunit;

public sealed class TrailerNotificationAvailabilityTests
{
    [Theory]
    [InlineData("/movies/Film/Film-trailer.mkv")]
    [InlineData("/movies/Film/Film.trailer.mp4")]
    [InlineData("/movies/Film/Film_trailer.mp4")]
    [InlineData("/movies/Film/Film- trailer.mp4")]
    [InlineData("/movies/Film/trailer.mp4")]
    [InlineData("/movies/Film/TRAILERS/Official.mp4")]
    public void TrailersStaySilentBeforePlaceholderClassification(string path)
    {
        Assert.False(LibraryNotificationPolicy.ShouldNotify(new Movie { Path = path }, true));
        Assert.False(LibraryNotificationPolicy.ShouldNotify(new Episode { Path = path }, true));
    }

    [Fact]
    public void RealTitlesThatContainTheWordTrailerAreNotSuppressed()
    {
        Assert.True(LibraryNotificationPolicy.ShouldNotify(new Movie
            { Path = "/movies/Trailer Park Boys/Trailer Park Boys.mkv" }, true));
        Assert.False(LibraryNotificationPolicy.ShouldNotify(new Episode
            { Path = "/tv/Show/S01E01.mkv", ExtraType = ExtraType.Trailer }, true));
    }

    [Fact]
    public void SeriesOnlyNotifiesWhenARealEpisodeExistsAndHonorsPreference()
    {
        var library = DispatchProxy.Create<ILibraryManager, EpisodeLibraryProxy>();
        var proxy = (EpisodeLibraryProxy)(object)library;
        var series = new Series { Id = Guid.NewGuid() };
        Assert.False(LibraryNotificationPolicy.ShouldNotify(series, true, library));
        proxy.Episodes = [new Episode { Path = "/tv/Show/trailers/Preview.mp4" }];
        Assert.False(LibraryNotificationPolicy.ShouldNotify(series, true, library));
        proxy.Episodes = [new Episode { Path = "/tv/Show/S01E01.mkv", IsVirtualItem = true }];
        Assert.False(LibraryNotificationPolicy.ShouldNotify(series, true, library));
        proxy.Episodes = [new Episode { Path = "/tv/Show/S01E01.mkv" }];
        Assert.True(LibraryNotificationPolicy.ShouldNotify(series, true, library));
        Assert.False(LibraryNotificationPolicy.ShouldNotify(series, false, library));
        Assert.Equal(series.Id, proxy.Queries.Last().ParentId);
    }

    [Fact]
    public void SeriesSearchPassesAnEntireTrailerPageBeforeItsFirstRealEpisode()
    {
        var library = DispatchProxy.Create<ILibraryManager, EpisodeLibraryProxy>();
        var proxy = (EpisodeLibraryProxy)(object)library;
        proxy.Episodes = Enumerable.Range(0, 32).Select(_ => (BaseItem)new Episode
            { Path = "/tv/Show/trailers/Preview.mp4" }).Append(new Episode
            { Path = "/tv/Show/S01E01.mkv" }).ToArray();
        Assert.True(LibraryNotificationPolicy.ShouldNotify(new Series(), true, library));
        Assert.Equal(new[] { 0, 32 }, proxy.Queries.Select(q => q.StartIndex ?? 0));
        Assert.All(proxy.Queries, q =>
        {
            Assert.True(q.Recursive);
            Assert.False(q.IsVirtualItem);
            Assert.False(q.IsPlaceHolder);
            Assert.Equal(new[] { BaseItemKind.Episode }, q.IncludeItemTypes);
        });
    }
}

public class EpisodeLibraryProxy : DispatchProxy
{
    public IReadOnlyList<BaseItem> Episodes { get; set; } = [];
    public List<InternalItemsQuery> Queries { get; } = [];
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method?.Name == nameof(ILibraryManager.GetItemList) && args is [InternalItemsQuery query])
        {
            Queries.Add(query);
            return Episodes.Skip(query.StartIndex ?? 0).Take(query.Limit ?? int.MaxValue).ToArray();
        }
        throw new NotSupportedException(method?.Name);
    }
}
