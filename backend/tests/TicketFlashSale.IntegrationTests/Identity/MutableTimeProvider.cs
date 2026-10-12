namespace TicketFlashSale.IntegrationTests.Identity;

internal sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = initialUtcNow;

    public MutableTimeProvider()
        : this(DateTimeOffset.UtcNow.AddMinutes(-2))
    {
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
}
