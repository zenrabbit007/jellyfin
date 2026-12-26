using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Reels;
using MediaBrowser.Model.Globalization;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace MediaBrowser.Providers.Reels;

/// <summary>
/// Scheduled task that generates highlight reels for enabled libraries.
/// </summary>
public class ReelImagesTask : IScheduledTask
{
    private const int QueryPageLimit = 100;

    private readonly ILogger<ReelImagesTask> _logger;
    private readonly ILibraryManager _libraryManager;
    private readonly ILocalizationManager _localization;
    private readonly IReelManager _reelManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReelImagesTask"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="libraryManager">The library manager.</param>
    /// <param name="localization">The localization manager.</param>
    /// <param name="reelManager">The reel manager.</param>
    public ReelImagesTask(
        ILogger<ReelImagesTask> logger,
        ILibraryManager libraryManager,
        ILocalizationManager localization,
        IReelManager reelManager)
    {
        _libraryManager = libraryManager;
        _logger = logger;
        _localization = localization;
        _reelManager = reelManager;
    }

    /// <inheritdoc />
    public string Name => "Generate Highlight Reels";

    /// <inheritdoc />
    public string Description => "Generates highlight reels for videos in libraries with reel extraction enabled.";

    /// <inheritdoc />
    public string Key => "RefreshReels";

    /// <inheritdoc />
    public string Category => _localization.GetLocalizedString("TasksLibraryCategory");

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return
        [
            new TaskTriggerInfo
            {
                Type = TaskTriggerInfoType.DailyTrigger,
                TimeOfDayTicks = TimeSpan.FromHours(4).Ticks
            }
        ];
    }

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var query = new InternalItemsQuery
        {
            MediaTypes = [MediaType.Video],
            SourceTypes = [SourceType.Library],
            IsVirtualItem = false,
            IsFolder = false,
            Recursive = true,
            IncludeOwnedItems = true,
            Limit = QueryPageLimit
        };

        var numberOfVideos = _libraryManager.GetCount(query);
        var startIndex = 0;
        var numComplete = 0;

        while (startIndex < numberOfVideos)
        {
            query.StartIndex = startIndex;
            var videos = _libraryManager.GetItemList(query).OfType<Video>();

            foreach (var video in videos)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var libraryOptions = _libraryManager.GetLibraryOptions(video);
                    if (libraryOptions is not null && libraryOptions.EnableReelExtraction)
                    {
                        await _reelManager.RefreshReelDataAsync(video, false, libraryOptions, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating reel for {ItemName}", video.Name);
                }

                numComplete++;
                progress.Report(100d * numComplete / numberOfVideos);
            }

            startIndex += QueryPageLimit;
        }

        progress.Report(100);
    }
}
