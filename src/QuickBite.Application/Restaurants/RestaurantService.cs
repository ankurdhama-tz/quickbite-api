using FluentValidation;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Persistence;
using QuickBite.Application.Dishes;
using QuickBite.Domain.Common;
using QuickBite.Domain.Restaurants;

namespace QuickBite.Application.Restaurants;

public interface IRestaurantService
{
    Task<RestaurantResponse> CreateAsync(CreateRestaurantRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken = default);
    Task<RestaurantDetailsResponse> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<RestaurantResponse> SetStatusAsync(Guid id, SetRestaurantStatusRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// The restaurant use cases (US-01 to US-04). Each method follows the same recipe:
/// validate the request (400) → load what's needed (404) → let the entity apply its rules → save → map to a response.
/// </summary>
internal sealed class RestaurantService(
    IRestaurantRepository restaurants,
    IDishRepository dishes,
    IUnitOfWork unitOfWork,
    IValidator<CreateRestaurantRequest> createValidator,
    IValidator<SetRestaurantStatusRequest> statusValidator,
    IValidator<RestaurantListQuery> listValidator,
    TimeProvider clock,
    ILogger<RestaurantService> logger) : IRestaurantService
{
    public async Task<RestaurantResponse> CreateAsync(CreateRestaurantRequest request, CancellationToken cancellationToken = default)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        // The validator guaranteed these are present; "!" tells the compiler we know.
        var restaurant = Restaurant.Create(request.Name!, request.City!, clock.GetUtcNow());   // starts closed (AC2)
        restaurants.Add(restaurant);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Restaurant {RestaurantId} onboarded in {City}", restaurant.Id, restaurant.City);
        return restaurant.ToResponse();
    }

    public async Task<PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken cancellationToken = default)
    {
        await listValidator.ValidateAndThrowAsync(query, cancellationToken);

        var page = await restaurants.ListAsync(query, cancellationToken);
        return page.Map(r => r.ToResponse());
    }

    public async Task<RestaurantDetailsResponse> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var restaurant = await restaurants.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Restaurant {id} was not found.");    // AC2

        var availableDishes = await dishes.CountAvailableAsync(id, cancellationToken);
        return restaurant.ToDetailsResponse(availableDishes);
    }

    public async Task<RestaurantResponse> SetStatusAsync(Guid id, SetRestaurantStatusRequest request, CancellationToken cancellationToken = default)
    {
        await statusValidator.ValidateAndThrowAsync(request, cancellationToken);

        var restaurant = await restaurants.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Restaurant {id} was not found.");

        if (request.IsOpen!.Value)
            restaurant.Open();
        else
            restaurant.Close();

        // EF Core is tracking the loaded entity, so this writes only the changed column.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Restaurant {RestaurantId} is now {RestaurantState}",
            restaurant.Id, restaurant.IsOpen ? "open" : "closed");
        return restaurant.ToResponse();
    }
}
