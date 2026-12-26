#nullable disable

#pragma warning disable CS1591

using System.Collections.Generic;

namespace MediaBrowser.Controller.MediaEncoding
{
    /// <summary>
    /// The result of extracting trickplay images from a video.
    /// </summary>
    /// <param name="TempDirectory">The directory containing the extracted images.</param>
    /// <param name="IsKeyFrameOnly">Whether the images were extracted from keyframes only.</param>
    /// <param name="KeyframeTimestampsMs">Sorted source keyframe timestamps observed during extraction, or null when not captured.</param>
    public sealed record TrickplayImageExtractionResult(
        string TempDirectory,
        bool IsKeyFrameOnly,
        IReadOnlyList<long> KeyframeTimestampsMs);
}
