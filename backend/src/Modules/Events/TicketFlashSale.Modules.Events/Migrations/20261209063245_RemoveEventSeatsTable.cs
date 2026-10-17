using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlashSale.Modules.Events.Migrations
{
    /// <inheritdoc />
    public partial class RemoveEventSeatsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_seats",
                schema: "events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "event_seats",
                schema: "events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_tier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    held_by = table.Column<Guid>(type: "uuid", nullable: true),
                    hold_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_seats", x => x.id);
                    table.ForeignKey(
                        name: "fk_event_seats_events_event_id",
                        column: x => x.event_id,
                        principalSchema: "events",
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_event_seats_seats_seat_id",
                        column: x => x.seat_id,
                        principalSchema: "events",
                        principalTable: "seats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_event_seats_sections_section_id",
                        column: x => x.section_id,
                        principalSchema: "events",
                        principalTable: "sections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_event_seats_ticket_tiers_ticket_tier_id",
                        column: x => x.ticket_tier_id,
                        principalSchema: "events",
                        principalTable: "ticket_tiers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_event_id_seat_id",
                schema: "events",
                table: "event_seats",
                columns: new[] { "event_id", "seat_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_event_id_section_id_status",
                schema: "events",
                table: "event_seats",
                columns: new[] { "event_id", "section_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_seat_id",
                schema: "events",
                table: "event_seats",
                column: "seat_id");

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_section_id",
                schema: "events",
                table: "event_seats",
                column: "section_id");

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_status_hold_until",
                schema: "events",
                table: "event_seats",
                columns: new[] { "status", "hold_until" });

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_ticket_tier_id",
                schema: "events",
                table: "event_seats",
                column: "ticket_tier_id");
        }
    }
}
