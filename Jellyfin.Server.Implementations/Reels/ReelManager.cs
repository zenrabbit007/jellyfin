using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Reels;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.MediaInfo;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Server.Implementations.Reels;

/// <summary>
/// Generates and locates pre-generated highlight reels stored in hidden
/// <c>.reels/&lt;version&gt;</c> directories alongside the media.
/// </summary>
public class ReelManager : IReelManager
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly ILibraryManager _libraryManager;
    private readonly IMediaEncoder _mediaEncoder;
    private readonly IServerConfigurationManager _config;
    private readonly ILogger<ReelManager> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReelManager"/> class.
    /// </summary>
    /// <param name="libraryManager">The library manager.</param>
    /// <param name="mediaEncoder">The media encoder.</param>
    /// <param name="config">The configuration manager.</param>
    /// <param name="logger">The logger.</param>
    public ReelManager(
        ILibraryManager libraryManager,
        IMediaEncoder mediaEncoder,
        IServerConfigurationManager config,
        ILogger<ReelManager> logger)
    {
        _libraryManager = libraryManager;
        _mediaEncoder = mediaEncoder;
        _config = config;
        _logger = logger;
    }

    /// <inheritdoc />
    public string? GetReelPath(BaseItem item)
    {
        if (item is null || string.IsNullOrEmpty(item.Path))
        {
            return null;
        }

        var version = GetVersion();
        var libraryOptions = _libraryManager.GetLibraryOptions(item) ?? new LibraryOptions();
        var mediaPath = GetMediaReelPath(item, libraryOptions, version);
        var internalPath = GetInternalReelPath(item, version);
        if (libraryOptions.SaveReelsWithMedia)
        {
            if (IsComplete(mediaPath))
            {
                return mediaPath;
            }

            if (IsComplete(internalPath))
            {
                return internalPath;
            }
        }
        else
        {
            if (IsComplete(internalPath))
            {
                return internalPath;
            }

            if (IsComplete(mediaPath))
            {
                return mediaPath;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task RefreshReelDataAsync(Video video, bool replace, LibraryOptions libraryOptions, CancellationToken cancellationToken)
    {
        if (video is null || string.IsNullOrEmpty(video.Path))
        {
            return;
        }

        if (libraryOptions is null || !libraryOptions.EnableReelExtraction)
        {
            return;
        }

        var options = _config.Configuration.ReelOptions;
        var version = GetVersion(options);
        var finalPath = GetOutputPath(video, libraryOptions, version);
        if (finalPath is null)
        {
            return;
        }

        if (!replace && IsComplete(finalPath))
        {
            return;
        }

        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!replace && IsComplete(finalPath))
            {
                return;
            }

            if (!replace)
            {
                var alternatePath = libraryOptions.SaveReelsWithMedia
                    ? GetInternalReelPath(video, version)
                    : GetMediaReelPath(video, libraryOptions, version);
                if (!string.IsNullOrEmpty(alternatePath) && IsComplete(alternatePath))
                {
                    var targetDirectory = Path.GetDirectoryName(finalPath);
                    if (!string.IsNullOrEmpty(targetDirectory))
                    {
                        Directory.CreateDirectory(targetDirectory);
                    }

                    MoveReelFile(alternatePath, finalPath);
                    _logger.LogInformation("Moved reel for {Path} -> {Output}", video.Path, finalPath);
                    return;
                }
            }

            var mediaInfo = await _mediaEncoder.GetMediaInfo(
                new MediaInfoRequest
                {
                    MediaSource = new MediaSourceInfo
                    {
                        Path = video.Path,
                        Protocol = MediaProtocol.File
                    },
                    ExtractChapters = true,
                    MediaType = DlnaProfileType.Video
                },
                cancellationToken).ConfigureAwait(false);

            var durationMs = (int)((mediaInfo.RunTimeTicks ?? 0) / TimeSpan.TicksPerMillisecond);
            if (durationMs <= 0)
            {
                _logger.LogDebug("Reel skipped for {Path}: no runtime", video.Path);
                return;
            }

            var videoStream = mediaInfo.MediaStreams?.FirstOrDefault(s => s.Type == MediaStreamType.Video);
            var height = videoStream?.Height ?? 0;
            var bitrate = mediaInfo.Bitrate ?? videoStream?.BitRate ?? 0;
            var chapters = (mediaInfo.Chapters ?? Array.Empty<ChapterInfo>())
                .Select(c => (int)(c.StartPositionTicks / TimeSpan.TicksPerMillisecond))
                .ToList();

            var (maxClips, clipMs) = ShapeFor(height, bitrate);
            var starts = PickClips(durationMs, chapters, maxClips, clipMs);
            if (starts.Count < 2)
            {
                _logger.LogDebug("Reel skipped for {Path}: too short", video.Path);
                return;
            }

            var directory = Path.GetDirectoryName(finalPath);
            if (string.IsNullOrEmpty(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            var tempPath = finalPath + "." + Guid.NewGuid().ToString("N") + ".tmp.webm";
            try
            {
                _logger.LogInformation("Generating reel for {Path} ({Clips} clips)", video.Path, starts.Count);
                var success = await RunFfmpegAsync(video.Path, starts, clipMs, tempPath, options, cancellationToken).ConfigureAwait(false);
                if (!success || !IsComplete(tempPath))
                {
                    return;
                }

                File.Move(tempPath, finalPath, true);
                _logger.LogInformation("Generated reel for {Path} -> {Output} ({Bytes} bytes)", video.Path, finalPath, new FileInfo(finalPath).Length);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch (IOException)
                {
                }
            }
        }
        finally
        {
            Gate.Release();
        }
    }

    private static void MoveReelFile(string source, string destination)
    {
        try
        {
            File.Move(source, destination, true);
        }
        catch (IOException)
        {
            File.Copy(source, destination, true);
            File.Delete(source);
        }
    }

    private string GetVersion(ReelOptions? options = null)
    {
        var version = (options ?? _config.Configuration.ReelOptions).Version;
        return string.IsNullOrWhiteSpace(version) ? "v1" : version;
    }

    private static bool IsComplete(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length > 0;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private string? GetOutputPath(Video video, LibraryOptions libraryOptions, string version)
    {
        if (libraryOptions.SaveReelsWithMedia)
        {
            var mediaPath = GetMediaReelPath(video, libraryOptions, version);
            if (!string.IsNullOrEmpty(mediaPath))
            {
                return mediaPath;
            }
        }

        return GetInternalReelPath(video, version);
    }

    private string GetInternalReelPath(BaseItem item, string version)
    {
        var id = item.Id.ToString("D", CultureInfo.InvariantCulture);
        return Path.Combine(_config.ApplicationPaths.DataPath, "reels", version, id[..2], id + ".webm");
    }

    private string? GetMediaReelPath(BaseItem item, LibraryOptions libraryOptions, string version)
    {
        if (string.IsNullOrEmpty(item.Path))
        {
            return null;
        }

        var root = FindLibraryRoot(item, libraryOptions);
        if (string.IsNullOrEmpty(root))
        {
            return null;
        }

        var relative = Path.GetRelativePath(root, item.Path);
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            root = Path.GetDirectoryName(item.Path);
            if (string.IsNullOrEmpty(root))
            {
                return null;
            }

            relative = Path.GetRelativePath(root, item.Path);
        }

        var relativeReel = Path.ChangeExtension(relative, ".webm");
        return string.IsNullOrEmpty(relativeReel)
            ? null
            : Path.Combine(root, ".reels", version, relativeReel);
    }

    private static string? FindLibraryRoot(BaseItem item, LibraryOptions libraryOptions)
    {
        var path = item.Path;
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        string? best = null;
        foreach (var info in libraryOptions.PathInfos ?? Array.Empty<MediaPathInfo>())
        {
            var candidate = info.Path?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.IsNullOrEmpty(candidate))
            {
                continue;
            }

            var prefix = candidate + Path.DirectorySeparatorChar;
            if ((path.Equals(candidate, StringComparison.Ordinal) || path.StartsWith(prefix, StringComparison.Ordinal))
                && (best is null || candidate.Length > best.Length))
            {
                best = candidate;
            }
        }

        return best;
    }

    private static (int MaxClips, int ClipMs) ShapeFor(int height, int bitrate)
    {
        if (height >= 2160 || bitrate >= 40_000_000)
        {
            return (3, 2000);
        }

        if (height >= 1440 || bitrate >= 25_000_000)
        {
            return (4, 2000);
        }

        return (6, 1500);
    }

    private static List<int> PickClips(int durationMs, IReadOnlyList<int> chapterStartsMs, int maxClips, int clipMs)
    {
        var clips = new List<int>();
        if (durationMs < 2 * clipMs)
        {
            return clips;
        }

        var margin = Math.Min(5000, durationMs / 20);
        var lowest = margin;
        var highest = Math.Max(lowest, durationMs - margin - clipMs);
        var span = highest - lowest;

        var starts = chapterStartsMs.Where(s => s >= 0 && s < durationMs).OrderBy(s => s).ToList();
        var chapters = new List<(int Start, int End)>();
        foreach (var start in starts)
        {
            if (chapters.Count > 0)
            {
                var last = chapters[^1];
                chapters[^1] = (last.Start, start);
            }

            chapters.Add((start, durationMs));
        }

        List<int> anchors;
        if (chapters.Count >= 3)
        {
            anchors = chapters.Select(c => (c.Start + c.End) / 2 - clipMs / 2).ToList();
        }
        else
        {
            var count = Math.Max(1, Math.Min(maxClips, span / clipMs));
            anchors = Enumerable.Range(0, count)
                .Select(i => lowest + span * (2 * i + 1) / (2 * count))
                .ToList();
        }

        var chosen = anchors.Count > maxClips
            ? Enumerable.Range(0, maxClips).Select(i => anchors[i * anchors.Count / maxClips]).ToList()
            : anchors;

        foreach (var anchor in chosen)
        {
            var start = Math.Max(lowest, Math.Min(highest, anchor));
            if (clips.Count > 0 && start < clips[^1] + clipMs)
            {
                continue;
            }

            clips.Add(start);
        }

        return clips;
    }

    private async Task<bool> RunFfmpegAsync(
        string videoPath,
        IReadOnlyList<int> starts,
        int clipMs,
        string outputPath,
        ReelOptions options,
        CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _mediaEncoder.EncoderPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        void Add(string arg) => psi.ArgumentList.Add(arg);
        Add("-hide_banner");
        Add("-loglevel");
        Add("error");
        Add("-nostats");

        var clipSeconds = (clipMs / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        foreach (var start in starts)
        {
            Add("-ss");
            Add((start / 1000.0).ToString("0.000", CultureInfo.InvariantCulture));
            Add("-t");
            Add(clipSeconds);
            Add("-i");
            Add(videoPath);
        }

        var filters = new List<string>();
        for (var i = 0; i < starts.Count; i++)
        {
            filters.Add($"[{i}:v]scale='min(iw,{options.Width})':-2:flags=area:out_range=tv,format=yuv420p,setsar=1[v{i}]");
        }

        var joined = string.Concat(Enumerable.Range(0, starts.Count).Select(i => $"[v{i}]"));
        filters.Add($"{joined}concat=n={starts.Count}:v=1:a=0[out]");

        Add("-filter_complex");
        Add(string.Join(';', filters));
        Add("-map");
        Add("[out]");
        Add("-an");
        Add("-c:v");
        Add("libvpx-vp9");
        Add("-deadline");
        Add("realtime");
        Add("-cpu-used");
        Add(options.CpuUsed.ToString(CultureInfo.InvariantCulture));
        Add("-crf");
        Add(options.Crf.ToString(CultureInfo.InvariantCulture));
        Add("-b:v");
        Add("0");
        Add("-row-mt");
        Add("1");
        Add("-f");
        Add("webm");
        Add("-y");
        Add(outputPath);

        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to start ffmpeg for reel of {Path}", videoPath);
            return false;
        }

        try
        {
            process.PriorityClass = options.ProcessPriority;
        }
        catch (Exception)
        {
            // Process priority is best-effort.
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromMinutes(5));
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(true);
            }
            catch (InvalidOperationException)
            {
            }

            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            _logger.LogError("Reel generation timed out for {Path}", videoPath);
            return false;
        }

        await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            _logger.LogError("ffmpeg failed for reel of {Path} (exit {ExitCode}): {Error}", videoPath, process.ExitCode, stderr.Trim());
            return false;
        }

        return true;
    }
}
