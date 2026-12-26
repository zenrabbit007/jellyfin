using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Configuration;

namespace MediaBrowser.Controller.Reels;

/// <summary>
/// Manages pre-generated highlight reels stored alongside the media.
/// </summary>
public interface IReelManager
{
    /// <summary>
    /// Gets the path of the existing reel for an item, or <c>null</c> if none exists.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The reel file path or <c>null</c>.</returns>
    string? GetReelPath(BaseItem item);

    /// <summary>
    /// Generates a reel for a video if missing (or when <paramref name="replace"/> is true).
    /// </summary>
    /// <param name="video">The video.</param>
    /// <param name="replace">Whether to regenerate an existing reel.</param>
    /// <param name="libraryOptions">The item's library options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the generation.</returns>
    Task RefreshReelDataAsync(Video video, bool replace, LibraryOptions libraryOptions, CancellationToken cancellationToken);
}
