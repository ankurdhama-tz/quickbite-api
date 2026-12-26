using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Orders;

namespace QuickBite.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Produces("application/json")]
public sealed class OrdersController(IOrderService orders) : ControllerBase
{
    /// <summary>US-10: place an order.</summary>
    [HttpPost]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDetailsResponse>> Place(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await orders.PlaceAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    /// <summary>US-11: the full details of one order.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailsResponse>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await orders.GetAsync(id, cancellationToken));

    /// <summary>US-13: move the order to its next status. Body: { "status": "Preparing" }.</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDetailsResponse>> ChangeStatus(
        Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await orders.ChangeStatusAsync(id, request, cancellationToken));

    /// <summary>US-14: cancel the order (only while it is Placed).</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDetailsResponse>> Cancel(Guid id, CancellationToken cancellationToken) =>
        Ok(await orders.CancelAsync(id, cancellationToken));
}
