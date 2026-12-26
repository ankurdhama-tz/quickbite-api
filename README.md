# QuickBite API

A food-ordering backend: restaurants publish menus, customers place orders, restaurant managers move orders through their lifecycle.
Built with **.NET 10**, **ASP.NET Core** controllers, **EF Core 10** and **PostgreSQL 17**, in a Clean Architecture layout.

All 16 user stories are implemented: Sprint 1 (US-01 to US-14), plus Sprint 2 (US-15, US-16), which ships as **database migrations on top of Sprint 1** rather than a rebuild.

---

## Run it from a fresh clone

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Docker (Docker Desktop on Windows/macOS).

```bash
git clone <this repository> quickbite
cd quickbite

docker compose up -d                      # PostgreSQL 17 on localhost:5433
dotnet run --project src/QuickBite.Api    # http://localhost:5152
```

On startup in Development the API:

1. **applies every EF Core migration** (it creates the database the first time and upgrades it after that), then
2. **seeds sample data** if the database is empty: 3 restaurants (one closed), 9 dishes (one unavailable) and 3 customers. Their IDs are fixed (see `SeedIds.cs`), so the `.http` file can use them.

Then open [src/QuickBite.Api/QuickBite.Api.http](src/QuickBite.Api/QuickBite.Api.http) in Visual Studio 2022 (17.12+), Rider, or VS Code with the *REST Client* extension, and run the requests from top to bottom.
It covers **every user story, including the failure cases** (all 75 requests return the status code their title states), and it can be run repeatedly.
The OpenAPI document is at `http://localhost:5152/openapi/v1.json`.

> **Why port 5433?** It leaves 5432 free for any PostgreSQL already installed on your machine. To change it, set `POSTGRES_PORT` for Docker Compose and update the connection string in `appsettings.Development.json`.

### Run the tests

```bash
dotnet test                                   # everything
dotnet test tests/QuickBite.UnitTests         # 181 unit tests, no database, < 1 s
dotnet test tests/QuickBite.IntegrationTests  # 32 integration tests: Docker must be running
```

The integration tests start the real API in memory (`WebApplicationFactory`) against a **throwaway PostgreSQL 17 container** (Testcontainers). Your development database is never touched.

### Configuration

| Setting | Where | Default |
|---|---|---|
| Connection string `ConnectionStrings:QuickBite` | `appsettings.Development.json` | `Host=localhost;Port=5433;Database=quickbite;…` |
| Delivery fee `DeliveryFee:Fee` | `appsettings.json` | `40.00` |
| Free-delivery threshold `DeliveryFee:FreeDeliveryThreshold` | `appsettings.json` | `500.00` |

The delivery fee can be changed **without changing code** (US-10 AC8): edit `appsettings.json`, or set an environment variable such as `DeliveryFee__Fee=55`.
The values are validated when the app starts, so the app refuses to start with a negative fee.
Because they are read through `IOptionsSnapshot`, a change to the file applies to the next request without a restart.

### Database migrations

```bash
dotnet tool restore     # installs the pinned dotnet-ef 10.0.16
dotnet ef migrations list   --project src/QuickBite.Infrastructure --startup-project src/QuickBite.Api
dotnet ef migrations script --project src/QuickBite.Infrastructure --startup-project src/QuickBite.Api --idempotent
```

| Migration | Story | Change |
|---|---|---|
| `InitialCreate` | Sprint 1 | All tables, keys, indexes |
| `AddDishIsVegetarian` | US-15 | `Dishes.IsVegetarian boolean NOT NULL DEFAULT false`: every existing dish becomes "not vegetarian" and no data is lost |
| `AddOrderCancellationDetails` | US-16 | `Orders.CancellationReason varchar(250) NULL`, `Orders.CancelledAt timestamptz NULL`: orders cancelled before the upgrade keep `null` because their reason was never recorded |

Both Sprint 2 migrations were applied to a database that already held Sprint 1 data, and that data was checked afterwards.

---

## Endpoints

| Story | Method and route |
|---|---|
| US-01 Onboard a restaurant | `POST /api/restaurants` |
| US-02 Browse restaurants | `GET /api/restaurants?city=&isOpen=&sortBy=name\|joined&sortDirection=asc\|desc&page=&pageSize=` |
| US-03 View a restaurant | `GET /api/restaurants/{id}` |
| US-04 Open / close | `PATCH /api/restaurants/{id}/status` `{ "isOpen": true }` |
| US-05 Add a dish | `POST /api/restaurants/{restaurantId}/dishes` |
| US-06 Edit a dish | `PUT /api/restaurants/{restaurantId}/dishes/{dishId}` |
| US-07 Take off sale | `PATCH /api/restaurants/{restaurantId}/dishes/{dishId}/availability` `{ "isAvailable": false }` |
| US-08 Browse a menu | `GET /api/restaurants/{restaurantId}/dishes?category=&maxPrice=&availableOnly=&vegetarianOnly=&sortBy=name\|price&…` |
| US-09 Sign up | `POST /api/customers` (and `GET /api/customers/{id}`) |
| US-10 Place an order | `POST /api/orders` |
| US-11 View an order | `GET /api/orders/{id}` |
| US-12 Order history | `GET /api/customers/{id}/orders?status=&page=&pageSize=` |
| US-13 Move forward | `PATCH /api/orders/{id}/status` `{ "status": "Preparing" }` |
| US-14 Cancel | `POST /api/orders/{id}/cancel` `{ "reason": "…" }` |
| US-15 Vegetarian | `isVegetarian` on dish create/edit and on every dish; `vegetarianOnly=true` on the menu |
| US-16 Cancellation reason | `reason` on cancel; `cancellationReason` and `cancelledAt` on order details |

List endpoints return one page at a time in the shape `{ items, page, pageSize, totalCount, totalPages, hasPreviousPage, hasNextPage }`. The page size defaults to 20, with a maximum of 100.

### Status codes: the 400 / 422 convention

| Code | Meaning | Examples |
|---|---|---|
| **400** | The request **alone** shows the problem, with no database needed | missing or malformed field, value out of range, unsupported sort field, 0 or more than 20 dishes, quantity outside 1–10, same dish twice, missing or too-long cancellation reason |
| **404** | Something named in the request does not exist | unknown restaurant, dish, customer or order |
| **409** | Conflicts with the **current state** | duplicate email (any case); skipping, reversing or leaving a final status; cancelling an order that is no longer Placed |
| **422** | The request is valid, but a **business rule** blocks it once the data is loaded | restaurant closed; a dish that is unavailable or belongs to another restaurant (the response lists every problem dish) |
| **500** | A bug | logged with the exception; the client sees a generic message only |

So: if the request can be judged without looking anything up, it's 400; if the answer depends on what is in the database, it's 404, 409 or 422.
Every error is an RFC 9457 **ProblemDetails** document. A 400 carries `errors` keyed by JSON field path (for example `items[1].quantity`), and a 422 carries `problems`.

---

## Design

### The parts and why they are split this way

```
QuickBite.Api            HTTP only: controllers, JSON, exception → ProblemDetails, startup
   │
   ▼
QuickBite.Infrastructure EF Core: DbContext, mappings, migrations, repositories, seeding
   │
   ▼
QuickBite.Application    Use cases: services, request/response records, validators, repository interfaces
   │
   ▼
QuickBite.Domain         Business rules: entities, the order state machine, pricing, domain exceptions
```

The arrows show **compile-time references**, and every one points inward.
The Domain references nothing, and the Application layer knows nothing about EF Core or HTTP: it declares the interfaces it needs (`IOrderRepository`, `IUnitOfWork`), and Infrastructure implements them (*dependency inversion*). The project references enforce this rule, so a wrong dependency doesn't compile.

Why split it this way:

- **The rules live in one place and can be tested without anything else.** `Order.Place` checks the restaurant, the dishes and the quantities, takes the price snapshot and works out the fee. `Order.MoveTo` and `Order.Cancel` are the state machine. Entities have private setters and factory methods, so an invalid order can't be built. The domain tests run in milliseconds, with no database and no web server.
- **Each layer changes for one reason.** A new endpoint touches the API layer, a new column touches Infrastructure, and a new rule touches the Domain.
- **The API layer stays thin.** A controller binds the request, calls one service method and returns the result. It contains no `try/catch`; a single `IExceptionHandler` maps exception types to status codes.

### Key decisions

- **Money is `decimal`,** stored as `numeric(10,2)`, never `double`. Floating-point types can't represent ₹0.10 exactly.
- **Orders snapshot each dish's name and price** at the moment of ordering (US-06 AC2). Editing the menu later never changes an order, and the `.http` file demonstrates this.
- **Nothing that history depends on is ever deleted.** Dishes have no DELETE endpoint (they are taken off sale instead), and foreign keys use `Restrict`, so the database itself refuses a delete that would orphan an order. The only cascade is Order → OrderItems, which belong to their order.
- **The order lifecycle is a state machine inside `Order`.** The application can't set `Status` directly; it can only ask to move the order. The forward path is defined in one place.
- **Validation happens in two layers.** FluentValidation turns everything that can be judged from the request into a 400 with named fields. The domain then guards the same limits again as a last line of defence, so a programming mistake surfaces as a 500 instead of letting bad data through.
- **Email uniqueness is enforced twice.** The service checks first so it can return a friendly 409. A unique index on the normalised email catches two sign-ups that race each other, and its PostgreSQL error (23505) is translated into the same 409.
- **No N+1 queries.** Order details (US-11 AC3) are a single SQL projection that joins the restaurant, the customer and the items, and an integration test counts the SQL commands to keep it that way. Placing an order loads all its dishes in one `WHERE Id IN (…)` query.
- **Paging is generic.** `PagedResult<T>` and an `IQueryable<T>.ToPagedResultAsync()` extension are used by every list. Sort fields are a whitelist mapped to typed expressions, with the ID as a tie-breaker so that pages are stable.
- **Repositories return entities or finished pages, never `IQueryable`.** That keeps EF Core out of the Application layer.
- **Time is injected** (`TimeProvider`), so tests can control the clock and check timestamps exactly.
- **IDs are `Guid` version 7.** They are created in code (so the entity is complete before saving), they are time-ordered (so the B-tree index stays compact), and they can't be guessed the way sequential integers can.
- **Sprint 2 is an upgrade, not a rebuild.** The schema only changes through migrations (`EnsureCreated` is never used). New request fields are optional (`isVegetarian` defaults to false), so Sprint 1 clients keep working. A cancel request with no body gets the normal 400 naming `reason`.

### Logging

Logs are structured, using `ILogger<T>` message templates with named properties:
- `Order {OrderId} placed by customer {CustomerId} at restaurant {RestaurantId}: {DishCount} dishes, total {Total}`
- `Order {OrderId} status changed from {PreviousStatus} to {NewStatus}` (cancellations included)
- unexpected errors at `Error`, with the exception
- rejected requests (4xx) at `Warning`
- EF SQL at `Information` in Development and at `Warning` otherwise

### Project layout

```
src/
  QuickBite.Domain/          Common/ (Entity, Guard, DomainLimits, exceptions)  Restaurants/  Dishes/  Customers/  Orders/
  QuickBite.Application/     Common/ (paging, sorting, validation, IUnitOfWork)  one folder per feature:
                             contracts, validators, repository interface, service
  QuickBite.Infrastructure/  Persistence/ (DbContext, Configurations/, Migrations/, Repositories/, Seeding/)
  QuickBite.Api/             Controllers/  ErrorHandling/  Program.cs  QuickBite.Api.http
tests/
  QuickBite.UnitTests/       Domain/  Application/ (hand-written fakes)  Api/
  QuickBite.IntegrationTests/  WebApplicationFactory + Testcontainers PostgreSQL
docker-compose.yml           PostgreSQL 17 for development
```
