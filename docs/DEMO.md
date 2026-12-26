# QuickBite: 15-minute demo and code walkthrough

A running order for the review. The times are a guide; the **bold** lines are what to say, and the rest is what to do.

## Before the reviewer joins (5 minutes)

1. Start Docker Desktop, then run `docker compose up -d`.
2. Run `dotnet test`, so the green result (213 tests) is already on screen.
3. Run `dotnet run --project src/QuickBite.Api` and wait for "Now listening on http://localhost:5152".
4. Open these tabs in the IDE:
   - `src/QuickBite.Api/QuickBite.Api.http`
   - `Order.cs`
   - `GlobalExceptionHandler.cs`
   - `OrderRepository.cs`
   - the `Migrations` folder
5. In the `.http` file, run the first request (US-01) once, so later requests can use its ID.

---

## 0:00 – 1:30 · What it is and how it is built

- **"QuickBite is a food-ordering API covering all 16 stories, on .NET 10, EF Core and PostgreSQL. A fresh clone runs with `docker compose up` and `dotnet run`; it migrates and seeds itself."**
- Show the four `src` projects and explain the dependency direction: **"Api → Infrastructure → Application → Domain. Every reference points inward, and the Domain knows nothing about HTTP or EF Core, so the business rules can be tested in milliseconds."**
- **"Project references enforce this, so if Domain tried to use EF Core it wouldn't compile."**

## 1:30 – 6:00 · Live demo with the `.http` file (Sprint 1)

Run each request and point at one thing in each response.

1. **US-01:** onboard a restaurant. Point out the 201, the `Location` header and `isOpen: false`. Then run the 400 and point out that `errors` names both fields.
2. **US-02:** run `?city=pune&isOpen=true` (the city match ignores case), then `sortBy=rating`, which returns 400 because the sort fields are a whitelist.
3. **US-08:** run the filtered menu. Point out the paging fields `totalCount` and `totalPages`.
4. **US-10, the key story:**
   - Run the ₹340 order: **"₹40 fee, total ₹380."**
   - Run the ₹520 order: **"free delivery, because the threshold is ≥ ₹500. Both values come from `appsettings.json` and are validated at startup."**
   - Run the duplicate-dish request (**400**: "the request alone is wrong") and then Night Owl Cafe (**422**: "valid, but the restaurant is closed").
   - Run the mixed request: **"one 422 that lists both problem dishes, so the customer can fix everything in one go."**
   - **"That's the 400/422 convention: if you can tell from the request alone it's 400; if you have to look it up, it's 422."**
5. **Snapshot (US-06 AC2):** run the three snapshot steps. **"The menu price is now ₹999, but the order still says ₹280. Orders are financial records, so they store a copy of the dish name and price."**
6. **US-13 and US-14:**
   - Skip to Delivered: 409.
   - Move to Preparing: 200.
   - Try to cancel: 409, and point at the `detail` text. **"The response says why."**
   - Move on to Delivered, then try anything else: 409, because Delivered is final.

## 6:00 – 8:00 · Sprint 2 as a production upgrade

- Open the `Migrations` folder. **"Sprint 1 is treated as live, so there's no rebuild. There are two new migrations on top of it."**
- `AddDishIsVegetarian`: **"NOT NULL DEFAULT false. Every existing dish becomes 'not vegetarian' and no data is lost (AC2)."**
- `AddOrderCancellationDetails`: **"Both columns are nullable. An order cancelled before the upgrade has no known reason, so it stays null rather than getting a made-up value (AC4)."**
- Run the US-16 requests:
  - Cancel with **no body**. **"An old client gets our normal 400 naming `reason`."**
  - Cancel with a reason, then GET the order to show the reason and `cancelledAt`.
- Run `vegetarianOnly=true`. **"The flag is optional on create and edit, so Sprint 1 clients keep working."** If asked, mention the trade-off: a full `PUT` without the flag sets it back to false.

## 8:00 – 13:00 · Code walkthrough (follow one order through the layers)

1. **`OrdersController`:** **"It's thin: bind the request, call the service, return the result. There's no try/catch anywhere in the controllers."**
2. **`OrderService.PlaceAsync`:** the recipe is validate (400), load (404), call the domain, save, log, return. **"All the dishes load in one query, never one query per dish."**
3. **`Order.Place`** (Order.cs line 41): **"The rules live here: restaurant open, dishes belong and are available, snapshot, pricing."** Point out the private setters and factory method: an invalid `Order` can't be built.
4. **`Order.MoveTo` / `Cancel`** (lines 108 and 130): **"The state machine. The forward path is defined in one place, and Cancel is the only way to reach Cancelled."**
5. **`GlobalExceptionHandler`:** **"One switch maps exceptions to status codes: NotFound→404, Conflict→409, BusinessRule→422, validation→400, anything else→500, logged with the exception. Every error is ProblemDetails."**
6. **`OrderRepository.GetDetailsAsync`:** **"US-11 AC3: one SQL projection with joins."** Then show the integration test assertion `Assert.Equal(1, Factory.SqlCommands.Count)`. **"An EF interceptor counts the commands, so an N+1 regression fails the tests."**
7. **`QuickBiteDbContext.SaveChangesAsync`:** **"The service checks for a duplicate email first, but two sign-ups can race. The unique index catches the race, and PostgreSQL error 23505 becomes the same 409."**

## 13:00 – 15:00 · Tests and wrap-up

- **"181 unit tests cover the domain and services with hand-written fakes. 32 integration tests run the real API against a throwaway PostgreSQL in Docker via Testcontainers."**
- **"To prove the tests actually guard the rules, I broke them on purpose: changing `>=` to `>` in the fee rule turned the ₹500 tests red, and so did removing the vegetarian filter."**
- **"Logging is structured: order placed and status changed with named properties, and errors with the exception."**
- Close with: **"Everything's in the README: how to run it, the 400/422 convention and the design notes."**

---

## Likely questions

- **Why not MediatR or CQRS?** "Plain services are enough for 16 stories. A mediator adds indirection without a problem to solve here."
- **Why do repositories not return `IQueryable`?** "It would leak EF Core into the Application layer. Repositories return entities or finished pages instead."
- **Why Guid v7 rather than int?** "They're created in code, so the entity is complete before it's saved. They're time-ordered, so the index stays compact. And they can't be enumerated by guessing."
- **Why validate in both the validator and the domain?** "The validator gives the user a friendly 400 with named fields. The domain guard is the last line of defence against programmer error, so it surfaces as a 500 instead of bad data being stored."
- **Why can't a dish be deleted?** "Past orders refer to it. Dishes are taken off sale instead, and `Restrict` foreign keys make the database refuse any delete that would orphan history."
- **What happens if the fee config is wrong?** "`ValidateOnStart` stops the app at startup with a clear message, rather than failing on the first order."
