using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using Unwalked.Api.Sharing;
using Unwalked.Application.Errors;
using Unwalked.Application.Sharing;

namespace Unwalked.Api.Controllers;

/// <summary>
/// The web page behind a share link, so friends without the app can open it.
/// </summary>
[ApiController]
[Route("s")]
[AllowAnonymous]
public sealed class SharePageController(ShareService shares) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [SwaggerOperation(OperationId = "showSharePage", Summary = "The public web page of a shared achievement.", Description = "Anonymous. Returns an HTML page with the achievement name, date and image, and Open Graph tags for link previews. A removed share answers 404 with a short HTML page.")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ContentResult> Show(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var share = await shares.GetAsync(id, cancellationToken);
            var page = Url.Action(nameof(Show), "SharePage", new { id }, Request.Scheme)!;
            var image = Url.Action(nameof(SharesController.GetImage), "Shares", new { id }, Request.Scheme)!;
            return Content(SharePage.Render(share.AchievementName, share.AchievedOn, page, image), SharePage.ContentType);
        }
        catch (NotFoundException)
        {
            return new ContentResult { Content = SharePage.RenderMissing(), ContentType = SharePage.ContentType, StatusCode = StatusCodes.Status404NotFound };
        }
    }
}
