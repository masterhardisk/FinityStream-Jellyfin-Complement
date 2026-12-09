using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;

namespace Jellyfin.Plugin.FinityStream;

internal static class LibraryNotificationPolicy
{
    // Jellyfin also adds metadata-only Movie entries (for example, TrailerOnly).
    // Keep their library events, but do not announce a full movie becoming available.
    internal static bool ShouldNotify(BaseItem item, bool requested) =>
        requested && (item is not Movie movie || (!movie.IsPlaceHolder && !movie.IsVirtualItem));
}
