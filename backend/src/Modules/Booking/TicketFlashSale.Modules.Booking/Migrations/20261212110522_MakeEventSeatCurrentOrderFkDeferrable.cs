using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlashSale.Modules.Booking.Migrations
{
    /// <inheritdoc />
    public partial class MakeEventSeatCurrentOrderFkDeferrable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE booking.event_seats
                    ALTER CONSTRAINT fk_event_seats_orders_current_order_id DEFERRABLE INITIALLY IMMEDIATE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE booking.event_seats
                    ALTER CONSTRAINT fk_event_seats_orders_current_order_id NOT DEFERRABLE;
                """);
        }
    }
}
