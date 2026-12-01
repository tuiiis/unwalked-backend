using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using Unwalked.Api.Contracts;
using Unwalked.Application.Feedback;

namespace Unwalked.Api.Controllers;

/// <summary>
/// Anonymous feedback on recommendations and the aggregated statistics used in the study.
/// </summary>
[ApiController]
[Route("api/v1/feedback")]
[Produces("application/json")]
public sealed class FeedbackController(FeedbackService feedback) : ControllerBase
{
    [HttpPost]
    [Consumes("application/json")]
    [SwaggerOperation(
        OperationId = "submitFeedback",
        Summary = "Records anonymous, opt-in feedback on a recommendation.",
        Description = "Idempotent by eventId: repeating an event returns 200 instead of 201 and stores nothing.")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Submit(SubmitFeedbackRequest request, CancellationToken cancellationToken)
    {
        var novelty = request.Novelty is { } levels ? new SubmitNovelty(levels.Distance, levels.Area, levels.Recency, levels.Category) : null;
        var command = new SubmitFeedbackCommand(request.EventId, request.RecommendationType, request.Action, request.Category, novelty, request.Rating);
        var stored = await feedback.SubmitAsync(command, cancellationToken);
        return stored ? StatusCode(StatusCodes.Status201Created) : Ok();
    }

    [HttpGet("stats")]
    [SwaggerOperation(OperationId = "getFeedbackStats", Summary = "Acceptance and visit rates per recommendation type.", Description = "Acceptance rate is accepted over accepted plus dismissed. Visit rate is visited over accepted. Opened counts place cards the user opened. Confirmation rate is confirmed over confirmed plus rejected, for visits the tracker guessed and the user answered. Average rating covers confirmed visits rated 1 to 5. Rates are null when the denominator is zero. The novelty list repeats the same counts for each level of the four novelty measures the app reports. The range may span at most 366 days.")]
    [ProducesResponseType<FeedbackStatsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<FeedbackStatsResponse> Stats(
        [FromQuery, SwaggerParameter("First day, inclusive. Defaults to 30 days before 'to'.")] DateOnly? from,
        [FromQuery, SwaggerParameter("Last day, inclusive. Defaults to today (UTC).")] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var stats = await feedback.GetStatsAsync(from, to, cancellationToken);
        return new FeedbackStatsResponse(from, to, stats.Types.Select(RecommendationTypeStatsResponse.From).ToList(), stats.Novelty.Select(NoveltyLevelStatsResponse.From).ToList());
    }
}
