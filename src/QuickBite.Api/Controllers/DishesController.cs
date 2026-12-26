using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Dishes;

namespace QuickBite.Api.Controllers;

/// <summary>A restaurant's menu. Dishes live under their restaurant in the URL, because a dish belongs to exactly one.</summary>
[ApiController]
[Route("api/restaurants/{restaurantId:guid}/dishes")]
[Produces("application/json")]
public sealed class DishesController(IDishService service) : ControllerBase
{
    /// <summary>US-05: add a dish. It starts available.</summary>
    [HttpPost]
    [ProducesResponseType<DishResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DishResponse>> Add(Guid restaurantId, SaveDishRequest request, CancellationToken cancellationToken)
    {
        var dish = await service.AddAsync(restaurantId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { restaurantId, dishId = dish.Id }, dish);
    }

    /// <summary>US-08: browse the menu, filtered, sorted and paged.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<DishResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<DishResponse>>> GetMenu(
        Guid restaurantId, [FromQuery] MenuQuery query, CancellationToken cancellationToken) =>
        Ok(await service.GetMenuAsync(restaurantId, query, cancellationToken));

    /// <summary>One dish (the Location target of US-05).</summary>
    [HttpGet("{dishId:guid}")]
    [ProducesResponseType<DishResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DishResponse>> GetById(Guid restaurantId, Guid dishId, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(restaurantId, dishId, cancellationToken));

    /// <summary>US-06: replace a dish's name, description, price and category.</summary>
    [HttpPut("{dishId:guid}")]
    [ProducesResponseType<DishResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DishResponse>> Update(
        Guid restaurantId, Guid dishId, SaveDishRequest request, CancellationToken cancellationToken) =>
        Ok(await service.UpdateAsync(restaurantId, dishId, request, cancellationToken));

    /// <summary>US-07: take off sale or put back on sale. Body: { "isAvailable": false }.</summary>
    [HttpPatch("{dishId:guid}/availability")]
    [ProducesResponseType<DishResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DishResponse>> SetAvailability(
        Guid restaurantId, Guid dishId, SetDishAvailabilityRequest request, CancellationToken cancellationToken) =>
        Ok(await service.SetAvailabilityAsync(restaurantId, dishId, request, cancellationToken));
}
