using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.Modules.Booking.Data;

internal sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public const string Schema = "booking";

    public DbSet<EventSaleWindow> EventSaleWindows => Set<EventSaleWindow>();
    public DbSet<EventSeat> EventSeats => Set<EventSeat>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Ticket> Tickets => Set<Ticket>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
    }
}
