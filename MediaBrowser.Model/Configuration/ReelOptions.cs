using System.Diagnostics;

namespace MediaBrowser.Model.Configuration;

/// <summary>
/// Class ReelOptions.
/// </summary>
public class ReelOptions
{
    /// <summary>
    /// Gets or sets the maximum width of a generated reel.
    /// </summary>
    public int Width { get; set; } = 480;

    /// <summary>
    /// Gets or sets the libvpx-vp9 CRF value.
    /// </summary>
    public int Crf { get; set; } = 33;

    /// <summary>
    /// Gets or sets the libvpx-vp9 cpu-used value.
    /// </summary>
    public int CpuUsed { get; set; } = 8;

    /// <summary>
    /// Gets or sets the output recipe version folder under .reels.
    /// </summary>
    public string Version { get; set; } = "v1";

    /// <summary>
    /// Gets or sets the behavior used by the reel provider on library scan/update.
    /// </summary>
    public TrickplayScanBehavior ScanBehavior { get; set; } = TrickplayScanBehavior.NonBlocking;

    /// <summary>
    /// Gets or sets the process priority for the ffmpeg process.
    /// </summary>
    public ProcessPriorityClass ProcessPriority { get; set; } = ProcessPriorityClass.BelowNormal;

    /// <summary>
    /// Gets or sets the maximum number of reels generated concurrently.
    /// </summary>
    public int MaxConcurrentJobs { get; set; } = 1;
}
