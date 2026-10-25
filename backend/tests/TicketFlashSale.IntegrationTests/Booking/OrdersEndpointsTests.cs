using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.IntegrationTests.Booking;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class OrdersEndpointsTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;
    [Fact]
    public async Task OrdersEndpoints_WithoutAuthentication_ShouldReturn401Unauthorized()
    {
        using HttpClient client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });

        HttpResponseMessage postResp = await client.PostAsJsonAsync(
            "/api/v1/orders",
            new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [Guid.NewGuid()]));
        HttpResponseMessage getListResp = await client.GetAsync("/api/v1/orders");
        HttpResponseMessage getOneResp = await client.GetAsync($"/api/v1/orders/{Guid.NewGuid()}");
        HttpResponseMessage deleteResp = await client.DeleteAsync($"/api/v1/orders/{Guid.NewGuid()}");

        postResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        getListResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        getOneResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        deleteResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateOrder_InvalidRequests_ShouldReturn400ValidationFailed()
    {
        using HttpClient client = _factory.CreateAuthorizedClient(Guid.NewGuid());
        Guid seatId = Guid.NewGuid();

        CreateOrderRequest[] invalidRequests =
        [
            new(Guid.Empty, [seatId]),
            new(EventsDataSeeder.FlagshipEventId, []),
            new(EventsDataSeeder.FlagshipEventId, [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]),
            new(EventsDataSeeder.FlagshipEventId, [seatId, Guid.Empty]),
            new(EventsDataSeeder.FlagshipEventId, [seatId, seatId])
        ];

        foreach (CreateOrderRequest request in invalidRequests)
        {
            HttpResponseMessage resp = await client.PostAsJsonAsync("/api/v1/orders", request);
            resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(resp)).Should().Be("VALIDATION_FAILED");
        }
    }

    [Fact]
    public async Task CreateOrder_UnknownEventOrUnknownSeatOrEventNotOnSale_ShouldReturnExpectedProblemCodes()
    {
        using HttpClient client = _factory.CreateAuthorizedClient(Guid.NewGuid());

        // 1. Unknown Event -> 404 Event.NotFound
        HttpResponseMessage unknownEventResp = await client.PostAsJsonAsync(
            "/api/v1/orders",
            new CreateOrderRequest(Guid.NewGuid(), [Guid.NewGuid()]));
        unknownEventResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await OrdersWebAppFactory.ReadProblemCodeAsync(unknownEventResp)).Should().Be("Event.NotFound");

        // 2. Unknown Seat on Flagship Event -> 404 Seat.NotFound
        HttpResponseMessage unknownSeatResp = await client.PostAsJsonAsync(
            "/api/v1/orders",
            new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [Guid.NewGuid()]));
        unknownSeatResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await OrdersWebAppFactory.ReadProblemCodeAsync(unknownSeatResp)).Should().Be("Seat.NotFound");

        // 3. Event Not On Sale -> 400 Event.NotOnSale
        Guid futureEventId = Guid.NewGuid();
        DateTimeOffset now = _factory.Clock.GetUtcNow();
        await using (AsyncServiceScope scope = _factory.Services.CreateAsyncScope())
        {
            BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            db.EventSaleWindows.Add(new EventSaleWindow(
                futureEventId,
                SaleWindowStatus.Published,
                now.AddHours(2),
                now.AddHours(6),
                now.AddDays(5),
                "USD"));
            await db.SaveChangesAsync();
        }

        try
        {
            HttpResponseMessage notOnSaleResp = await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(futureEventId, [Guid.NewGuid()]));
            notOnSaleResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(notOnSaleResp)).Should().Be("Event.NotOnSale");
        }
        finally
        {
            await using AsyncServiceScope cleanupScope = _factory.Services.CreateAsyncScope();
            BookingDbContext cleanupDb = cleanupScope.ServiceProvider.GetRequiredService<BookingDbContext>();
            await cleanupDb.EventSaleWindows.Where(w => w.EventId == futureEventId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task CreateAndGetAndCancelOrder_HappyPath_ShouldReturnExpectedDtosAndUpdateDatabaseState()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid userId = Guid.NewGuid();
            using HttpClient client = _factory.CreateAuthorizedClient(userId);

            HttpResponseMessage createResp = await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]]));

            createResp.StatusCode.Should().Be(HttpStatusCode.Created);
            createResp.Headers.Location.Should().NotBeNull();

            OrderDetailsDto? created = await createResp.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions);
            created.Should().NotBeNull();
            created!.OrderId.Should().NotBeEmpty();
            created.EventId.Should().Be(EventsDataSeeder.FlagshipEventId);
            created.Status.Should().Be(OrderStatus.Pending);
            created.Currency.Should().Be("USD");
            created.ExpiresAt.Should().Be(created.ServerTime.AddMinutes(5));
            created.Items.Should().HaveCount(2);
            created.TotalAmount.Should().Be(created.Items.Sum(i => i.UnitPrice));
            createResp.Headers.Location!.ToString().Should().ContainEquivalentOf($"/api/v1/orders/{created.OrderId}");

            // GET /api/v1/orders/{id}
            HttpResponseMessage getResp = await client.GetAsync($"/api/v1/orders/{created.OrderId}");
            getResp.StatusCode.Should().Be(HttpStatusCode.OK);
            OrderDetailsDto? fetched = await getResp.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions);
            fetched.Should().NotBeNull();
            fetched!.OrderId.Should().Be(created.OrderId);
            fetched.Status.Should().Be(OrderStatus.Pending);
            fetched.Items.Should().HaveCount(2);

            // Advance clock slightly (still pending), then DELETE /api/v1/orders/{id}
            _factory.Clock.Advance(TimeSpan.FromSeconds(15));
            DateTimeOffset cancelTime = _factory.Clock.GetUtcNow();

            HttpResponseMessage deleteResp = await client.DeleteAsync($"/api/v1/orders/{created.OrderId}");
            deleteResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

            Order dbOrder = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == created.OrderId);
            dbOrder.Status.Should().Be(OrderStatus.Cancelled);
            dbOrder.UpdatedAt.Should().NotBeNull();
            dbOrder.UpdatedAt!.Value.Should().BeCloseTo(cancelTime, TimeSpan.FromMicroseconds(10));

            List<EventSeat> dbSeats = await db.EventSeats
                .AsNoTracking()
                .Where(es => es.Id == seats[0] || es.Id == seats[1])
                .ToListAsync();
            dbSeats.Should().AllSatisfy(s =>
            {
                s.Status.Should().Be(EventSeatStatus.Available);
                s.OwnerUserId.Should().BeNull();
                s.HeldUntil.Should().BeNull();
                s.CurrentOrderId.Should().BeNull();
                s.UpdatedAt.Should().NotBeNull();
                s.UpdatedAt!.Value.Should().BeCloseTo(cancelTime, TimeSpan.FromMicroseconds(10));
            });
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task GetAndDeleteOrder_EdgeCases_ForbiddenNotFoundCannotCancelAndExpired_ShouldMatchErrorMatrix()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid ownerId = Guid.NewGuid();
            Guid otherUserId = Guid.NewGuid();
            using HttpClient ownerClient = _factory.CreateAuthorizedClient(ownerId);
            using HttpClient otherClient = _factory.CreateAuthorizedClient(otherUserId);

            // Missing order -> 404 Order.NotFound
            Guid missingOrderId = Guid.NewGuid();
            HttpResponseMessage missingGet = await ownerClient.GetAsync($"/api/v1/orders/{missingOrderId}");
            HttpResponseMessage missingDelete = await ownerClient.DeleteAsync($"/api/v1/orders/{missingOrderId}");
            missingGet.StatusCode.Should().Be(HttpStatusCode.NotFound);
            missingDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(missingGet)).Should().Be("Order.NotFound");
            (await OrdersWebAppFactory.ReadProblemCodeAsync(missingDelete)).Should().Be("Order.NotFound");

            // Create two orders for owner
            OrderDetailsDto orderToCancel = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            OrderDetailsDto orderToExpire = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Other user GET & DELETE -> 403 Order.Forbidden
            HttpResponseMessage forbiddenGet = await otherClient.GetAsync($"/api/v1/orders/{orderToCancel.OrderId}");
            HttpResponseMessage forbiddenDelete = await otherClient.DeleteAsync($"/api/v1/orders/{orderToCancel.OrderId}");
            forbiddenGet.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            forbiddenDelete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenGet)).Should().Be("Order.Forbidden");
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenDelete)).Should().Be("Order.Forbidden");

            // Cancel order once -> 204; cancel again -> 409 Order.CannotCancel
            HttpResponseMessage firstDelete = await ownerClient.DeleteAsync($"/api/v1/orders/{orderToCancel.OrderId}");
            firstDelete.StatusCode.Should().Be(HttpStatusCode.NoContent);

            HttpResponseMessage secondDelete = await ownerClient.DeleteAsync($"/api/v1/orders/{orderToCancel.OrderId}");
            secondDelete.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(secondDelete)).Should().Be("Order.CannotCancel");

            // Advance clock past 5 minutes so orderToExpire is past ExpiresAt
            _factory.Clock.Advance(TimeSpan.FromMinutes(6));

            // GET expired Pending order -> 200 OK with effective Status == Expired (0 ms lag)
            HttpResponseMessage expiredGet = await ownerClient.GetAsync($"/api/v1/orders/{orderToExpire.OrderId}");
            expiredGet.StatusCode.Should().Be(HttpStatusCode.OK);
            OrderDetailsDto? expiredDto = await expiredGet.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions);
            expiredDto.Should().NotBeNull();
            expiredDto!.Status.Should().Be(OrderStatus.Expired);
            expiredDto.ServerTime.Should().Be(_factory.Clock.GetUtcNow());

            // DELETE expired Pending order -> 409 Order.Expired
            HttpResponseMessage expiredDelete = await ownerClient.DeleteAsync($"/api/v1/orders/{orderToExpire.OrderId}");
            expiredDelete.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(expiredDelete)).Should().Be("Order.Expired");
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task GetMyOrders_PaginationAndLazyStatusFiltering_ShouldOrderNewestFirstAndEvaluateExpiration()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(4);
            Guid userId = Guid.NewGuid();
            using HttpClient client = _factory.CreateAuthorizedClient(userId);

            // Order 1: will expire
            OrderDetailsDto order1 = (await (await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Advance 3 minutes, create Order 2 (will be cancelled) and Order 3 (stays Pending)
            _factory.Clock.Advance(TimeSpan.FromMinutes(3));

            OrderDetailsDto order2 = (await (await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;
            (await client.DeleteAsync($"/api/v1/orders/{order2.OrderId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

            OrderDetailsDto order3 = (await (await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[2], seats[3]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Advance 2 minutes -> now = T0 + 5m: order1 expired, order2 Cancelled, order3 Pending (created at T0 + 3m, expires at T0 + 8m)
            _factory.Clock.Advance(TimeSpan.FromMinutes(2));

            // Page 1 (size 2) -> [order3, order2], HasNextPage = true
            SliceResult<OrderSummaryDto>? page1 = await client.GetFromJsonAsync<SliceResult<OrderSummaryDto>>(
                "/api/v1/orders?pageNumber=1&pageSize=2",
                OrdersWebAppFactory.JsonOptions);
            page1.Should().NotBeNull();
            page1!.Items.Should().HaveCount(2);
            page1.HasNextPage.Should().BeTrue();
            page1.HasPreviousPage.Should().BeFalse();
            page1.Items[0].OrderId.Should().Be(order3.OrderId);
            page1.Items[0].Status.Should().Be(OrderStatus.Pending);
            page1.Items[0].SeatCount.Should().Be(2);
            page1.Items[1].OrderId.Should().Be(order2.OrderId);
            page1.Items[1].Status.Should().Be(OrderStatus.Cancelled);

            // Page 2 (size 2) -> [order1] with lazy Expired status, HasNextPage = false
            SliceResult<OrderSummaryDto>? page2 = await client.GetFromJsonAsync<SliceResult<OrderSummaryDto>>(
                "/api/v1/orders?pageNumber=2&pageSize=2",
                OrdersWebAppFactory.JsonOptions);
            page2.Should().NotBeNull();
            page2!.Items.Should().ContainSingle();
            page2.HasNextPage.Should().BeFalse();
            page2.HasPreviousPage.Should().BeTrue();
            page2.Items[0].OrderId.Should().Be(order1.OrderId);
            page2.Items[0].Status.Should().Be(OrderStatus.Expired);

            // Filter status=Pending -> only order3 (excludes expired Pending order1)
            SliceResult<OrderSummaryDto>? pendingFilter = await client.GetFromJsonAsync<SliceResult<OrderSummaryDto>>(
                "/api/v1/orders?status=Pending",
                OrdersWebAppFactory.JsonOptions);
            pendingFilter.Should().NotBeNull();
            pendingFilter!.Items.Should().ContainSingle(o => o.OrderId == order3.OrderId);

            // Filter status=Expired -> includes lazy-expired Pending order1
            SliceResult<OrderSummaryDto>? expiredFilter = await client.GetFromJsonAsync<SliceResult<OrderSummaryDto>>(
                "/api/v1/orders?status=Expired",
                OrdersWebAppFactory.JsonOptions);
            expiredFilter.Should().NotBeNull();
            expiredFilter!.Items.Should().ContainSingle(o => o.OrderId == order1.OrderId && o.Status == OrderStatus.Expired);

            // Filter status=Cancelled -> order2
            SliceResult<OrderSummaryDto>? cancelledFilter = await client.GetFromJsonAsync<SliceResult<OrderSummaryDto>>(
                "/api/v1/orders?status=Cancelled",
                OrdersWebAppFactory.JsonOptions);
            cancelledFilter.Should().NotBeNull();
            cancelledFilter!.Items.Should().ContainSingle(o => o.OrderId == order2.OrderId);
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
