using FluentAssertions;
using NetArchTest.Rules;
using Xunit;

namespace TicketFlashSale.ArchitectureTests;

public class ModuleBoundaryTests
{
    [Fact]
    public void Shared_ShouldNotReference_AnyModule()
    {
        var result = Types.InAssembly(typeof(TicketFlashSale.Shared.Primitives.IIntegrationEvent).Assembly)
            .ShouldNot()
            .HaveDependencyOn("TicketFlashSale.Modules")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Shared_ShouldNotReference_API()
    {
        var result = Types.InAssembly(typeof(TicketFlashSale.Shared.Primitives.IIntegrationEvent).Assembly)
            .ShouldNot()
            .HaveDependencyOn("TicketFlashSale.API")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }
}
