using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Reels;
using MediaBrowser.Model.Configuration;

namespace MediaBrowser.Providers.Reels;

/// <summary>
/// Class ReelProvider. Generates highlight reels during library scans/refreshes
/// for libraries with reel extraction enabled.
/// </summary>
public class ReelProvider : ICustomMetadataProvider<Episode>,
    ICustomMetadataProvider<MusicVideo>,
    ICustomMetadataProvider<Movie>,
    ICustomMetadataProvider<Trailer>,
    ICustomMetadataProvider<Video>,
    IHasItemChangeMonitor,
    IHasOrder,
    IForcedProvider
{
    private readonly IServerConfigurationManager _config;
    private readonly IReelManager _reelManager;
    private readonly ILibraryManager _libraryManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReelProvider"/> class.
    /// </summary>
    /// <param name="config">The configuration manager.</param>
    /// <param name="reelManager">The reel manager.</param>
    /// <param name="libraryManager">The library manager.</param>
    public ReelProvider(
        IServerConfigurationManager config,
        IReelManager reelManager,
        ILibraryManager libraryManager)
    {
        _config = config;
        _reelManager = reelManager;
        _libraryManager = libraryManager;
    }

    /// <inheritdoc />
    public string Name => "Reel Provider";

    /// <inheritdoc />
    public int Order => 110;

    /// <inheritdoc />
    public bool HasChanged(BaseItem item, IDirectoryService directoryService)
    {
        if (item.IsFileProtocol)
        {
            var file = directoryService.GetFile(item.Path);
            if (file is not null && item.HasChanged(file.LastWriteTimeUtc))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public Task<ItemUpdateType> FetchAsync(Episode item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchInternal(item, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ItemUpdateType> FetchAsync(MusicVideo item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchInternal(item, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ItemUpdateType> FetchAsync(Movie item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchInternal(item, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ItemUpdateType> FetchAsync(Trailer item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchInternal(item, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ItemUpdateType> FetchAsync(Video item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchInternal(item, cancellationToken);
    }

    private async Task<ItemUpdateType> FetchInternal(Video video, CancellationToken cancellationToken)
    {
        var libraryOptions = _libraryManager.GetLibraryOptions(video);
        if (libraryOptions is null || !libraryOptions.ExtractReelsDuringLibraryScan)
        {
            return ItemUpdateType.None;
        }

        if (_config.Configuration.ReelOptions.ScanBehavior == TrickplayScanBehavior.Blocking)
        {
            await _reelManager.RefreshReelDataAsync(video, false, libraryOptions, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _ = _reelManager.RefreshReelDataAsync(video, false, libraryOptions, cancellationToken);
        }

        return ItemUpdateType.None;
    }
}
