using TicketFlashSale.Modules.Booking.Features.CreateOrder;

namespace TicketFlashSale.UnitTests.Booking;

public class AdvisoryLockKeyGeneratorTests
{
    [Fact]
    public void ForEventUser_SameInputs_ShouldBeDeterministic()
    {
        Guid eventId = Guid.Parse("44444444-4444-4444-4444-444444444401");
        Guid userId = Guid.Parse("11111111-1111-1111-1111-111111111101");

        long first = AdvisoryLockKeyGenerator.ForEventUser(eventId, userId);
        long second = AdvisoryLockKeyGenerator.ForEventUser(eventId, userId);

        first.Should().Be(second);
    }

    [Fact]
    public void ForEventUser_DifferentEventOrUserOrSwapped_ShouldProduceDistinctKeys()
    {
        Guid eventA = Guid.Parse("44444444-4444-4444-4444-444444444401");
        Guid eventB = Guid.Parse("44444444-4444-4444-4444-444444444402");
        Guid userA = Guid.Parse("11111111-1111-1111-1111-111111111101");
        Guid userB = Guid.Parse("11111111-1111-1111-1111-111111111102");

        long keyAA = AdvisoryLockKeyGenerator.ForEventUser(eventA, userA);
        long keyAB = AdvisoryLockKeyGenerator.ForEventUser(eventA, userB);
        long keyBA = AdvisoryLockKeyGenerator.ForEventUser(eventB, userA);
        long keySwapped = AdvisoryLockKeyGenerator.ForEventUser(userA, eventA);

        keyAA.Should().NotBe(keyAB);
        keyAA.Should().NotBe(keyBA);
        keyAB.Should().NotBe(keyBA);
        keyAA.Should().NotBe(keySwapped);
    }
}
