using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Restaurants;

namespace QuickBite.Api.Controllers;

/// <summary>
/// Thin by design: translate HTTP into a service call and the result back into HTTP. No business rules,
/// no try/catch (the global exception handler turns exceptions into 400/404/409/422).
/// </summary>
[ApiController]
[Route("api/restaurants")]
[Produces("application/json")]
public sealed class RestaurantsController(IRestaurantService service) : ControllerBase
{
    /// <summary>US-01: onboard a restaurant. Starts closed.</summary>
    [HttpPost]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RestaurantResponse>> Create(CreateRestaurantRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);

        // AC3: 201 Created, the body, and a Location header pointing at GET /api/restaurants/{id}.
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>US-02: browse restaurants, filtered, sorted and paged.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RestaurantResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<RestaurantResponse>>> List(
        [FromQuery] RestaurantListQuery query, CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(query, cancellationToken));

    /// <summary>US-03: one restaurant's details, with its available dish count.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<RestaurantDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RestaurantDetailsResponse>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(id, cancellationToken));

    /// <summary>US-04: open or close. Body: { "isOpen": true }.</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RestaurantResponse>> SetStatus(
        Guid id, SetRestaurantStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await service.SetStatusAsync(id, request, cancellationToken));
}
