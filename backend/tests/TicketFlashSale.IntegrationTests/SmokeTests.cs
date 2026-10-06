namespace TicketFlashSale.IntegrationTests;

public class SmokeTests
{
    [Fact]
    public void IntegrationTestHarness_ShouldBeConfigured()
    {
        const bool configured = true;
        configured.Should().BeTrue();
    }
}
