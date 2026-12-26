using System;
using System.ComponentModel.DataAnnotations;
using Jellyfin.Api.Attributes;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Reels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Api.Controllers;

/// <summary>
/// Reel controller.
/// </summary>
[Route("")]
[Authorize]
[Tags("Reels")]
public class ReelController : BaseJellyfinApiController
{
    private readonly ILibraryManager _libraryManager;
    private readonly IReelManager _reelManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReelController"/> class.
    /// </summary>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="reelManager">Instance of the <see cref="IReelManager"/> interface.</param>
    public ReelController(ILibraryManager libraryManager, IReelManager reelManager)
    {
        _libraryManager = libraryManager;
        _reelManager = reelManager;
    }

    /// <summary>
    /// Gets the pre-generated highlight reel for an item.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <response code="200">Reel returned.</response>
    /// <response code="404">Reel not found.</response>
    /// <returns>A <see cref="FileResult"/> containing the reel WebM file.</returns>
    [HttpGet("Videos/{itemId}/Reel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesFile("video/webm")]
    public ActionResult GetReel([FromRoute, Required] Guid itemId)
    {
        var item = _libraryManager.GetItemById(itemId);
        if (item is null)
        {
            return NotFound();
        }

        var path = _reelManager.GetReelPath(item);
        if (string.IsNullOrEmpty(path))
        {
            return NotFound();
        }

        return new PhysicalFileResult(path, "video/webm") { EnableRangeProcessing = true };
    }
}
