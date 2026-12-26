using FluentValidation;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Common.Paging;
using QuickBite.Application.Common.Persistence;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Common;
using QuickBite.Domain.Dishes;

namespace QuickBite.Application.Dishes;

public interface IDishService
{
    Task<DishResponse> AddAsync(Guid restaurantId, SaveDishRequest request, CancellationToken cancellationToken = default);
    Task<DishResponse> GetAsync(Guid restaurantId, Guid dishId, CancellationToken cancellationToken = default);
    Task<DishResponse> UpdateAsync(Guid restaurantId, Guid dishId, SaveDishRequest request, CancellationToken cancellationToken = default);
    Task<DishResponse> SetAvailabilityAsync(Guid restaurantId, Guid dishId, SetDishAvailabilityRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<DishResponse>> GetMenuAsync(Guid restaurantId, MenuQuery query, CancellationToken cancellationToken = default);
}

/// <summary>The menu use cases (US-05 to US-08). Same recipe: validate → load (404) → entity rules → save → map.</summary>
internal sealed class DishService(
    IDishRepository dishes,
    IRestaurantRepository restaurants,
    IUnitOfWork unitOfWork,
    IValidator<SaveDishRequest> saveValidator,
    IValidator<SetDishAvailabilityRequest> availabilityValidator,
    IValidator<MenuQuery> menuValidator,
    ILogger<DishService> logger) : IDishService
{
    public async Task<DishResponse> AddAsync(Guid restaurantId, SaveDishRequest request, CancellationToken cancellationToken = default)
    {
        await saveValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureRestaurantExistsAsync(restaurantId, cancellationToken);                   // US-05 AC4

        var dish = Dish.Create(restaurantId, request.Name!, request.Description, request.Price!.Value, request.Category!.Value,
            request.IsVegetarian ?? false);                                                   // US-15 AC1
        dishes.Add(dish);                                                                     // available by default (AC3)
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dish {DishId} added to restaurant {RestaurantId}", dish.Id, restaurantId);
        return dish.ToResponse();
    }

    public async Task<DishResponse> GetAsync(Guid restaurantId, Guid dishId, CancellationToken cancellationToken = default) =>
        (await LoadDishAsync(restaurantId, dishId, cancellationToken)).ToResponse();

    public async Task<DishResponse> UpdateAsync(Guid restaurantId, Guid dishId, SaveDishRequest request, CancellationToken cancellationToken = default)
    {
        await saveValidator.ValidateAndThrowAsync(request, cancellationToken);                // US-06 AC1: same rules
        var dish = await LoadDishAsync(restaurantId, dishId, cancellationToken);

        // Orders keep their own snapshot of name and price (D2), so this cannot change a placed order (AC2).
        dish.Update(request.Name!, request.Description, request.Price!.Value, request.Category!.Value,
            request.IsVegetarian ?? false);                                                   // US-15 AC1
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dish {DishId} updated", dish.Id);
        return dish.ToResponse();
    }

    public async Task<DishResponse> SetAvailabilityAsync(Guid restaurantId, Guid dishId, SetDishAvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        await availabilityValidator.ValidateAndThrowAsync(request, cancellationToken);
        var dish = await LoadDishAsync(restaurantId, dishId, cancellationToken);

        if (request.IsAvailable!.Value)
            dish.MarkAvailable();
        else
            dish.MarkUnavailable();                                                           // never deleted (US-07 AC2)

        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dish {DishId} is now {Availability}", dish.Id, dish.IsAvailable ? "available" : "unavailable");
        return dish.ToResponse();
    }

    public async Task<PagedResult<DishResponse>> GetMenuAsync(Guid restaurantId, MenuQuery query, CancellationToken cancellationToken = default)
    {
        await menuValidator.ValidateAndThrowAsync(query, cancellationToken);
        await EnsureRestaurantExistsAsync(restaurantId, cancellationToken);                   // US-08 AC4

        var page = await dishes.ListMenuAsync(restaurantId, query, cancellationToken);
        return page.Map(d => d.ToResponse());
    }

    private async Task EnsureRestaurantExistsAsync(Guid restaurantId, CancellationToken cancellationToken)
    {
        if (!await restaurants.ExistsAsync(restaurantId, cancellationToken))
            throw new NotFoundException($"Restaurant {restaurantId} was not found.");
    }

    /// <summary>
    /// A dish is addressed through its restaurant (/restaurants/{r}/dishes/{d}). A dish that exists but belongs to
    /// another restaurant is reported as not found, so one restaurant's URL can never edit another's dish.
    /// </summary>
    private async Task<Dish> LoadDishAsync(Guid restaurantId, Guid dishId, CancellationToken cancellationToken)
    {
        var dish = await dishes.GetByIdAsync(dishId, cancellationToken);
        if (dish is null || dish.RestaurantId != restaurantId)
            throw new NotFoundException($"Dish {dishId} was not found in restaurant {restaurantId}.");
        return dish;
    }
}
