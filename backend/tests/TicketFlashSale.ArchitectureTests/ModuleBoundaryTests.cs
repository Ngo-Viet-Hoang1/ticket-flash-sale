using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetArchTest.Rules;

namespace TicketFlashSale.ArchitectureTests;

public class ModuleBoundaryTests
{
    private static readonly Assembly SharedAssembly =
        typeof(TicketFlashSale.Shared.Primitives.IIntegrationEvent).Assembly;

    private static readonly Assembly ApiAssembly =
        Assembly.Load("TicketFlashSale.API");

    private static readonly (string Name, Assembly Assembly)[] ModuleAssemblies =
    [
        ("Identity", Assembly.Load("TicketFlashSale.Modules.Identity")),
        ("Events", Assembly.Load("TicketFlashSale.Modules.Events")),
        ("Booking", Assembly.Load("TicketFlashSale.Modules.Booking")),
        ("Payments", Assembly.Load("TicketFlashSale.Modules.Payments"))
    ];

    [Fact]
    public void Shared_ShouldNotReference_AnyModule()
    {
        var result = Types.InAssembly(SharedAssembly)
            .ShouldNot()
            .HaveDependencyOn("TicketFlashSale.Modules")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Shared_ShouldNotReference_API()
    {
        var result = Types.InAssembly(SharedAssembly)
            .ShouldNot()
            .HaveDependencyOn("TicketFlashSale.API")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Modules_ShouldNotReference_OtherModules_Or_API()
    {
        foreach (var (moduleName, assembly) in ModuleAssemblies)
        {
            var forbiddenDependencies = ModuleAssemblies
                .Where(m => m.Name != moduleName)
                .Select(m => $"TicketFlashSale.Modules.{m.Name}")
                .Append("TicketFlashSale.API")
                .ToArray();

            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenDependencies)
                .GetResult();

            result.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' violated boundary rules: {FormatFailures(result)}");
        }
    }

    [Fact]
    public void AllModules_PersistenceServicesHandlersAndValidators_ShouldBeInternal()
    {
        foreach (var (moduleName, assembly) in ModuleAssemblies)
        {
            var dbContextResult = Types.InAssembly(assembly)
                .That()
                .Inherit(typeof(DbContext))
                .Should()
                .NotBePublic()
                .GetResult();

            var dataTypesResult = Types.InAssembly(assembly)
                .That()
                .ResideInNamespace($"TicketFlashSale.Modules.{moduleName}.Data")
                .And()
                .AreClasses()
                .Should()
                .NotBePublic()
                .GetResult();

            var servicesResult = Types.InAssembly(assembly)
                .That()
                .ResideInNamespace($"TicketFlashSale.Modules.{moduleName}.Services")
                .Should()
                .NotBePublic()
                .GetResult();

            var handlersResult = Types.InAssembly(assembly)
                .That()
                .ImplementInterface(typeof(IRequestHandler<,>))
                .Or()
                .ImplementInterface(typeof(IRequestHandler<>))
                .Should()
                .NotBePublic()
                .GetResult();

            var validatorsResult = Types.InAssembly(assembly)
                .That()
                .Inherit(typeof(AbstractValidator<>))
                .Should()
                .NotBePublic()
                .GetResult();

            dbContextResult.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' DbContext must be internal: {FormatFailures(dbContextResult)}");
            dataTypesResult.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' Data types must be internal: {FormatFailures(dataTypesResult)}");
            servicesResult.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' Services must be internal: {FormatFailures(servicesResult)}");
            handlersResult.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' Handlers must be internal: {FormatFailures(handlersResult)}");
            validatorsResult.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' Validators must be internal: {FormatFailures(validatorsResult)}");
        }
    }

    [Fact]
    public void ApiControllers_ShouldNotDependOn_EntityFrameworkOrModuleDataLayers()
    {
        var forbidden = ModuleAssemblies
            .Select(m => $"TicketFlashSale.Modules.{m.Name}.Data")
            .Append("Microsoft.EntityFrameworkCore")
            .ToArray();

        var result = Types.InAssembly(ApiAssembly)
            .That()
            .Inherit(typeof(ControllerBase))
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(FormatFailures(result));
    }

    [Fact]
    public void Modules_ShouldNotReference_OpenTelemetry()
    {
        foreach (var (moduleName, assembly) in ModuleAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny("OpenTelemetry", "Npgsql.OpenTelemetry")
                .GetResult();

            result.IsSuccessful.Should().BeTrue(
                because: $"Module '{moduleName}' must not reference OpenTelemetry: {FormatFailures(result)}");
        }
    }

    private static string FormatFailures(TestResult result) =>
        result.FailingTypeNames is null ? string.Empty : string.Join(", ", result.FailingTypeNames);
}
