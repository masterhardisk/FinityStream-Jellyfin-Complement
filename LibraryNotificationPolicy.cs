#nullable enable
using System.Text.RegularExpressions;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.FinityStream;

internal static partial class LibraryNotificationPolicy
{
    // Silent library events still refresh clients. Visible alerts require real content.
    internal static bool ShouldNotify(BaseItem item, bool requested, ILibraryManager? library = null)
    {
        if (!requested) return false;
        return item switch
        {
            Video video => IsAvailableVideo(video),
            Series series => library is not null && HasAvailableEpisodes(series, library),
            _ => false,
        };
    }

    private static bool IsAvailableVideo(Video video) => !video.IsPlaceHolder && !video.IsVirtualItem
        && video.ExtraType is null && !string.IsNullOrWhiteSpace(video.Path) && !IsTrailerPath(video.Path);

    private static bool IsTrailerPath(string path)
    {
        var normalized = path.Replace('\\', '/');
        return string.Equals(Path.GetFileName(Path.GetDirectoryName(normalized)), "trailers", StringComparison.OrdinalIgnoreCase)
            || TrailerSuffix().IsMatch(Path.GetFileNameWithoutExtension(normalized));
    }

    [GeneratedRegex(@"(?:^|[-_.]\s*)trailer$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrailerSuffix();

    private static bool HasAvailableEpisodes(Series series, ILibraryManager library)
    {
        const int pageSize = 32;
        for (var offset = 0; ; offset += pageSize)
        {
            var episodes = library.GetItemList(new InternalItemsQuery
            {
                ParentId = series.Id, Recursive = true,
                IncludeItemTypes = [BaseItemKind.Episode], IsVirtualItem = false, IsPlaceHolder = false,
                StartIndex = offset, Limit = pageSize, EnableTotalRecordCount = false,
            });
            if (episodes.OfType<Episode>().Any(IsAvailableVideo)) return true;
            if (episodes.Count < pageSize) return false;
        }
    }
}
