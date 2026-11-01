using MassTransit;
using MediatR;
using TicketFlashSale.Shared.Behaviors;

namespace TicketFlashSale.API.Extensions;

public static class PipelineExtensions
{
    public static IServiceCollection AddApplicationPipelines(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblies(
                typeof(PipelineExtensions).Assembly,
                typeof(TicketFlashSale.Shared.Primitives.IIntegrationEvent).Assembly,
                typeof(TicketFlashSale.Modules.Identity.IdentityModule).Assembly,
                typeof(TicketFlashSale.Modules.Events.EventsModule).Assembly,
                typeof(TicketFlashSale.Modules.Booking.BookingModule).Assembly,
                typeof(TicketFlashSale.Modules.Payments.PaymentsModule).Assembly
            );
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        });

        services.AddMassTransit(x =>
        {
            x.UsingInMemory((context, cfg) =>
            {
                cfg.ConfigureEndpoints(context);
            });
        });

        return services;
    }
}
