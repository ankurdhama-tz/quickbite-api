using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Customers;
using QuickBite.Application.Orders;

namespace QuickBite.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Produces("application/json")]
public sealed class CustomersController(ICustomerService customers, IOrderService orders) : ControllerBase
{
    /// <summary>US-09: sign up. A duplicate email (any letter case) is a 409.</summary>
    [HttpPost]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerResponse>> Register(RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = await customers.RegisterAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, customer);
    }

    /// <summary>One customer (the Location target of sign-up).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerResponse>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await customers.GetAsync(id, cancellationToken));

    /// <summary>US-12: my orders, newest first, optionally filtered by status (?status=Placed).</summary>
    [HttpGet("{id:guid}/orders")]
    [ProducesResponseType<PagedResult<OrderSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<OrderSummaryResponse>>> GetOrders(
        Guid id, [FromQuery] OrderHistoryQuery query, CancellationToken cancellationToken) =>
        Ok(await orders.ListForCustomerAsync(id, query, cancellationToken));
}
