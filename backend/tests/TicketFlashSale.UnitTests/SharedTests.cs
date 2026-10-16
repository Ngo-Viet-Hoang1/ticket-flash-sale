using System.Security.Claims;
using FluentAssertions;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using TicketFlashSale.API.Services;
using TicketFlashSale.Shared.Behaviors;
using TicketFlashSale.Shared.Exceptions;
using TicketFlashSale.Shared.Pagination;
using TicketFlashSale.Shared.Persistence.ValueGenerators;
using TicketFlashSale.Shared.Primitives;
using Xunit;
using ValidationException = TicketFlashSale.Shared.Exceptions.ValidationException;

namespace TicketFlashSale.UnitTests;

public class SharedTests
{
    private sealed record TestDomainEvent(Guid EventId) : IDomainEvent;

    private sealed class TestAggregateRoot : AggregateRoot<Guid>
    {
        public TestAggregateRoot(Guid id)
        {
            Id = id;
        }

        public void DoSomething()
        {
            AddDomainEvent(new TestDomainEvent(Id));
        }
    }

    private sealed record TestMoney(decimal Amount, string Currency) : ValueObject;

    private sealed class TestEntity : Entity<Guid>
    {
        public TestEntity(Guid id)
        {
            Id = id;
        }
    }

    private sealed class VersionedTestEntity : Entity<Guid>, IVersionedEntity
    {
        public VersionedTestEntity(Guid id, uint version)
        {
            Id = id;
            Version = version;
        }

        public uint Version { get; }
    }

    [Fact]
    public void VersionedEntity_ShouldImplementIVersionedEntity()
    {
        var id = Guid.NewGuid();
        var entity = new VersionedTestEntity(id, 1);

        entity.Should().BeAssignableTo<IVersionedEntity>();
        entity.Version.Should().Be(1);
    }

    [Fact]
    public void Entity_ShouldImplementIEntityAndProvideId()
    {
        var id = Guid.NewGuid();
        var entity = new TestEntity(id);

        entity.Should().BeAssignableTo<IEntity>();
        entity.Should().BeAssignableTo<IEntity<Guid>>();
        entity.Id.Should().Be(id);
    }

    [Fact]
    public void Entity_ShouldInitializeCreatedAtAndSupportUpdatedAt()
    {
        var id = Guid.NewGuid();
        var entity = new TestEntity(id);

        entity.Should().BeAssignableTo<IAuditableEntity>();
        entity.CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
        entity.UpdatedAt.Should().BeNull();

        var createdTime = DateTimeOffset.UtcNow.AddMinutes(-10);
        entity.SetCreatedAt(createdTime);
        entity.CreatedAt.Should().Be(createdTime);

        var updateTime = DateTimeOffset.UtcNow.AddMinutes(5);
        entity.SetUpdatedAt(updateTime);
        entity.UpdatedAt.Should().Be(updateTime);
    }

    [Fact]
    public void AggregateRoot_ShouldManageDomainEventsCorrectly()
    {
        var id = Guid.NewGuid();
        var aggregate = new TestAggregateRoot(id);

        aggregate.DomainEvents.Should().BeEmpty();

        aggregate.DoSomething();
        aggregate.DomainEvents.Should().HaveCount(1);
        aggregate.DomainEvents.First().Should().BeOfType<TestDomainEvent>();

        aggregate.ClearDomainEvents();
        aggregate.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ValueObject_ShouldSupportStructuralEquality()
    {
        var m1 = new TestMoney(100_000m, "VND");
        var m2 = new TestMoney(100_000m, "VND");
        var m3 = new TestMoney(200_000m, "VND");

        (m1 == m2).Should().BeTrue();
        m1.Equals(m2).Should().BeTrue();
        (m1 != m3).Should().BeTrue();
        m1.GetHashCode().Should().Be(m2.GetHashCode());
    }

    [Fact]
    public void NotFoundException_ShouldSetMessageAndCodeCorrectly()
    {
        const string message = "Event not found";
        var exception = new NotFoundException(message);

        exception.Message.Should().Be(message);
        exception.Code.Should().Be("NOT_FOUND");

        var customException = new NotFoundException("EVENT_NOT_FOUND", message);
        customException.Code.Should().Be("EVENT_NOT_FOUND");
    }

    [Fact]
    public void ConflictException_ShouldSetMessageAndCodeCorrectly()
    {
        const string message = "Seat is already held";
        var exception = new ConflictException(message);

        exception.Message.Should().Be(message);
        exception.Code.Should().Be("CONFLICT");

        var customException = new ConflictException("SEAT_ALREADY_HELD", message);
        customException.Code.Should().Be("SEAT_ALREADY_HELD");
    }

    [Fact]
    public void BusinessRuleException_ShouldSetMessageAndCodeCorrectly()
    {
        const string message = "Maximum 4 tickets allowed per user";
        var exception = new BusinessRuleException("MAX_TICKETS_EXCEEDED", message);

        exception.Message.Should().Be(message);
        exception.Code.Should().Be("MAX_TICKETS_EXCEEDED");
    }

    [Fact]
    public void ForbiddenException_ShouldSetDefaultMessageAndCode()
    {
        var exception = new ForbiddenException();

        exception.Message.Should().Be("You do not have permission to access this resource.");
        exception.Code.Should().Be("FORBIDDEN");
    }

    [Fact]
    public void ValidationException_ShouldStoreErrorsDictionaryAndCode()
    {
        var errors = new Dictionary<string, string[]>
        {
            { "Seats", ["Seats cannot be empty"] }
        };

        var exception = new ValidationException(errors);

        exception.Code.Should().Be("VALIDATION_FAILED");
        exception.Errors.Should().ContainKey("Seats");
        exception.Errors["Seats"].Should().Contain("Seats cannot be empty");
    }

    [Fact]
    public void PaginationExtensions_ShouldClampValuesProperly()
    {
        var items = Enumerable.Range(1, 30).ToList();

        var clampedHigh = items.ToSliceResult(-5, 999);
        clampedHigh.PageNumber.Should().Be(1);
        clampedHigh.PageSize.Should().Be(100);
        clampedHigh.Items.Should().HaveCount(30);
        clampedHigh.HasNextPage.Should().BeFalse();

        var clampedLow = items.ToSliceResult(0, -10);
        clampedLow.PageNumber.Should().Be(1);
        clampedLow.PageSize.Should().Be(20);
        clampedLow.Items.Should().HaveCount(20);
        clampedLow.HasNextPage.Should().BeTrue();
    }

    [Fact]
    public void PagedResult_ShouldCalculatePagesCorrectly()
    {
        var items = new List<string> { "item1", "item2" };
        var pagedResult = new PagedResult<string>(items, 1, 2, 5);

        pagedResult.TotalPages.Should().Be(3);
        pagedResult.HasPreviousPage.Should().BeFalse();
        pagedResult.HasNextPage.Should().BeTrue();
    }

    [Fact]
    public void PaginationExtensions_ToPagedResult_ShouldPaginateList()
    {
        var items = Enumerable.Range(1, 50).ToList();

        var result = items.ToPagedResult(2, 10);

        result.Items.Should().HaveCount(10);
        result.Items[0].Should().Be(11);
        result.Items[^1].Should().Be(20);
        result.TotalCount.Should().Be(50);
        result.TotalPages.Should().Be(5);
        result.HasPreviousPage.Should().BeTrue();
        result.HasNextPage.Should().BeTrue();
    }

    [Fact]
    public void PaginationExtensions_ToSliceResult_ShouldReturnHasNextPageTrue_WhenMoreItemsExist()
    {
        var items = Enumerable.Range(1, 25).ToList();

        var result = items.ToSliceResult(1, 10);

        result.Items.Should().HaveCount(10);
        result.Items[0].Should().Be(1);
        result.Items[^1].Should().Be(10);
        result.PageNumber.Should().Be(1);
        result.PageSize.Should().Be(10);
        result.HasPreviousPage.Should().BeFalse();
        result.HasNextPage.Should().BeTrue();
    }

    [Fact]
    public void PaginationExtensions_ToSliceResult_ShouldReturnHasNextPageFalse_OnFinalPage()
    {
        var items = Enumerable.Range(1, 25).ToList();

        var result = items.ToSliceResult(3, 10);

        result.Items.Should().HaveCount(5);
        result.Items[0].Should().Be(21);
        result.Items[^1].Should().Be(25);
        result.PageNumber.Should().Be(3);
        result.PageSize.Should().Be(10);
        result.HasPreviousPage.Should().BeTrue();
        result.HasNextPage.Should().BeFalse();
    }

    [Fact]
    public void PaginationExtensions_ToSliceResult_ShouldComputeHasPreviousPageCorrectly()
    {
        var items = Enumerable.Range(1, 20).ToList();

        var firstPage = items.ToSliceResult(1, 10);
        var secondPage = items.ToSliceResult(2, 10);

        firstPage.HasPreviousPage.Should().BeFalse();
        firstPage.HasNextPage.Should().BeTrue();

        secondPage.HasPreviousPage.Should().BeTrue();
        secondPage.HasNextPage.Should().BeFalse();
    }

    [Fact]
    public void ExecutionContextAccessor_ShouldResolveAuthenticatedUser()
    {
        var expectedUserId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, expectedUserId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext { User = principal };
        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(httpContext);

        var accessor = new ExecutionContextAccessor(httpContextAccessor);

        accessor.IsAuthenticated.Should().BeTrue();
        accessor.UserId.Should().Be(expectedUserId);
    }

    [Fact]
    public void ExecutionContextAccessor_ShouldReturnEmpty_WhenUnauthenticated()
    {
        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(new DefaultHttpContext());

        var accessor = new ExecutionContextAccessor(httpContextAccessor);

        accessor.IsAuthenticated.Should().BeFalse();
        accessor.UserId.Should().Be(Guid.Empty);
    }

    private sealed record SampleValidationRequest(string FullName, string Email);

    private sealed class SampleValidationRequestValidator : AbstractValidator<SampleValidationRequest>
    {
        public SampleValidationRequestValidator()
        {
            RuleFor(x => x.FullName).NotEmpty();
            RuleFor(x => x.Email).NotEmpty();
        }
    }

    [Fact]
    public async Task ValidationBehavior_ShouldNormalizePropertyKeysToCamelCase()
    {
        ValidationBehavior<SampleValidationRequest, string> behavior = new([new SampleValidationRequestValidator()]);

        Func<Task<string>> act = () => behavior.Handle(
            new SampleValidationRequest(string.Empty, string.Empty),
            () => Task.FromResult("ok"),
            CancellationToken.None);

        ValidationException exception = (await act.Should().ThrowAsync<ValidationException>()).Which;
        exception.Errors.Keys.Should().BeEquivalentTo(["fullName", "email"]);
    }

    [Fact]
    public void GuidV7ValueGenerator_ShouldGenerateVersion7TimeOrderedGuids()
    {
        GuidV7ValueGenerator generator = new();

        Guid first = generator.Next(null!);
        Guid second = generator.Next(null!);

        first.Version.Should().Be(7);
        second.Version.Should().Be(7);
        second.Should().NotBe(first);
    }
}
