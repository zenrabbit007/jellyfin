using System;
using System.Collections.Generic;
using Jellyfin.Database.Implementations.Entities;

namespace MediaBrowser.Model.Dto;

/// <summary>
/// The trick play API model.
/// </summary>
public record TrickplayInfoDto
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TrickplayInfoDto"/> class.
    /// </summary>
    /// <param name="info">The trick play info.</param>
    /// <param name="keyframeTimestampsMs">Source timestamp of each thumbnail when generated from keyframes.</param>
    public TrickplayInfoDto(TrickplayInfo info, IReadOnlyList<long>? keyframeTimestampsMs = null)
    {
        ArgumentNullException.ThrowIfNull(info);

        Width = info.Width;
        Height = info.Height;
        TileWidth = info.TileWidth;
        TileHeight = info.TileHeight;
        ThumbnailCount = info.ThumbnailCount;
        Interval = info.Interval;
        Bandwidth = info.Bandwidth;
        KeyframeTimestampsMs = keyframeTimestampsMs;
    }

    /// <summary>
    /// Gets the width of an individual thumbnail.
    /// </summary>
    public int Width { get; init; }

    /// <summary>
    /// Gets the height of an individual thumbnail.
    /// </summary>
    public int Height { get; init; }

    /// <summary>
    /// Gets the amount of thumbnails per row.
    /// </summary>
    public int TileWidth { get; init; }

    /// <summary>
    /// Gets the amount of thumbnails per column.
    /// </summary>
    public int TileHeight { get; init; }

    /// <summary>
    /// Gets the total amount of non-black thumbnails.
    /// </summary>
    public int ThumbnailCount { get; init; }

    /// <summary>
    /// Gets the interval in milliseconds between each trick play thumbnail.
    /// </summary>
    public int Interval { get; init; }

    /// <summary>
    /// Gets the peak bandwidth usage in bits per second.
    /// </summary>
    public int Bandwidth { get; init; }

    /// <summary>
    /// Gets the source timestamp in milliseconds of each thumbnail when the
    /// server generated trickplay from keyframes. Null for exact-interval tiles.
    /// </summary>
    public IReadOnlyList<long>? KeyframeTimestampsMs { get; init; }
}
