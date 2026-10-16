using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlashSale.Modules.Events.Migrations
{
    /// <inheritdoc />
    public partial class AddEventCategoryColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "events",
                table: "events",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Concert");

            migrationBuilder.CreateIndex(
                name: "ix_events_category_status_event_date",
                schema: "events",
                table: "events",
                columns: new[] { "category", "status", "event_date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_events_category_status_event_date",
                schema: "events",
                table: "events");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "events",
                table: "events");
        }
    }
}
