using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OutputCaching;
using Swashbuckle.AspNetCore.Annotations;
using Unwalked.Api.Caching;
using Unwalked.Api.Contracts;
using Unwalked.Application.Places;
using Unwalked.Application.Popular;

namespace Unwalked.Api.Controllers;

/// <summary>
/// Read-only search in the place catalogue by radius, bounding box or H3 cells. The two GET searches are cached for ten minutes.
/// </summary>
[ApiController]
[Route("api/v1/places")]
[Produces("application/json")]
public sealed class PlacesController(PlaceQueryService places, PopularPlaceService popular) : ControllerBase
{
    [HttpGet("popular")]
    [SwaggerOperation(OperationId = "findPopularPlaces", Summary = "Best known sights within 2 km, from Wikidata and OpenStreetMap.", Description = "Museums, castles, churches, parks, squares and monuments from Wikidata, plus sights that OpenStreetMap links to Wikidata, sorted by the number of Wikipedia language editions with an article about them. At most 30 places. The first search in an area can take up to a minute: the server then answers 202 with an empty list and a Retry-After header, and the client asks again. Answers are kept for 12 hours per area of about 5 km\u00b2. Clients must credit Wikidata (CC0) and OpenStreetMap contributors (ODbL). Answers 503 when Wikidata does not answer.")]
    [ProducesResponseType<IReadOnlyList<PopularPlaceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<IReadOnlyList<PopularPlaceResponse>>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<PopularPlaceResponse>>> FindPopular(
        [FromQuery, BindRequired, SwaggerParameter("Latitude in WGS84 degrees.", Required = true)] double lat,
        [FromQuery, BindRequired, SwaggerParameter("Longitude in WGS84 degrees.", Required = true)] double lon,
        CancellationToken cancellationToken)
    {
        var answer = await popular.NearAsync(lat, lon, cancellationToken);
        if (!answer.Ready)
        {
            Response.Headers.RetryAfter = "5";
            return StatusCode(StatusCodes.Status202Accepted, Array.Empty<PopularPlaceResponse>());
        }

        return answer.Places.Select(PopularPlaceResponse.From).ToList();
    }

    [HttpGet("near")]
    [OutputCache(PolicyName = PlaceOutputCache.Policy)]
    [SwaggerOperation(OperationId = "findPlacesNear", Summary = "Places within a radius of a point, nearest first.", Description = "Distance is geodesic in metres. A category matches either the primary or an alternate category of a place.")]
    [ProducesResponseType<IReadOnlyList<PlaceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<PlaceResponse>> FindNear(
        [FromQuery, BindRequired, SwaggerParameter("Latitude in WGS84 degrees.", Required = true)] double lat,
        [FromQuery, BindRequired, SwaggerParameter("Longitude in WGS84 degrees.", Required = true)] double lon,
        [FromQuery, BindRequired, SwaggerParameter("Search radius in metres, 10-5000.", Required = true)] double radius,
        [FromQuery, SwaggerParameter("Category code matched against primary and alternate categories.")] string? category,
        [FromQuery, SwaggerParameter("Maximum number of places, 1-200, default 50.")] int? limit,
        CancellationToken cancellationToken)
    {
        var found = await places.FindNearAsync(lat, lon, radius, category, limit, cancellationToken);
        return found.Select(PlaceResponse.From).ToList();
    }

    [HttpGet("in-bbox")]
    [OutputCache(PolicyName = PlaceOutputCache.Policy)]
    [SwaggerOperation(OperationId = "findPlacesInBoundingBox", Summary = "Places inside a bounding box, most confident first.", Description = "The box may cover at most 0.25 square degrees, for example 0.5 by 0.5 degrees, about 55 by 32 km around Vilnius.")]
    [ProducesResponseType<IReadOnlyList<PlaceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<PlaceResponse>> FindInBoundingBox(
        [FromQuery, BindRequired, SwaggerParameter("South edge latitude.", Required = true)] double minLat,
        [FromQuery, BindRequired, SwaggerParameter("West edge longitude.", Required = true)] double minLon,
        [FromQuery, BindRequired, SwaggerParameter("North edge latitude.", Required = true)] double maxLat,
        [FromQuery, BindRequired, SwaggerParameter("East edge longitude.", Required = true)] double maxLon,
        [FromQuery, SwaggerParameter("Category code.")] string? category,
        [FromQuery, SwaggerParameter("Maximum number of places, 1-200, default 50.")] int? limit,
        CancellationToken cancellationToken)
    {
        var found = await places.FindInBoundingBoxAsync(minLat, minLon, maxLat, maxLon, category, limit, cancellationToken);
        return found.Select(PlaceResponse.From).ToList();
    }

    [HttpPost("by-cells")]
    [Consumes("application/json")]
    [SwaggerOperation(OperationId = "findPlacesByCells", Summary = "Places inside H3 cells of resolution 7-11.", Description = "Each cell is expanded to its resolution 11 children. At most 500 cells and 20,000 expanded cells per request.")]
    [ProducesResponseType<IReadOnlyList<PlaceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<PlaceResponse>> FindByCells(PlacesByCellsRequest request, CancellationToken cancellationToken)
    {
        var found = await places.FindInCellsAsync(request.Cells, request.Category, request.Limit, cancellationToken);
        return found.Select(PlaceResponse.From).ToList();
    }
}
