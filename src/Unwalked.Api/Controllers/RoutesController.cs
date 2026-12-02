using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using Unwalked.Api.Contracts;
using Unwalked.Application.Routing;

namespace Unwalked.Api.Controllers;

[ApiController]
[Route("api/v1/routes")]
[Produces("application/json")]
public sealed class RoutesController(WalkingRouteService routes) : ControllerBase
{
    [HttpPost("walking")]
    [Consumes("application/json")]
    [SwaggerOperation(OperationId = "findWalkingRoute", Summary = "Walking route through 2-30 points in order.", Description = "The server asks the public OSRM instance of FOSSGIS, so the routing provider sees the server and not the phone. The request needs no account. Waypoints travel in the body and are neither stored nor logged. Clients must credit OpenStreetMap contributors (ODbL). Answers 404 when the points cannot be connected on foot and 503 when the routing server does not answer.")]
    [ProducesResponseType<WalkingRouteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<WalkingRouteResponse> FindWalking(WalkingRouteRequest request, CancellationToken cancellationToken) =>
        WalkingRouteResponse.From(await routes.FindAsync(request.ToCoordinates(), cancellationToken));
}
