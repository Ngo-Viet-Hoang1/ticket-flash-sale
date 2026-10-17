using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlashSale.Modules.Booking.Migrations
{
    /// <inheritdoc />
    public partial class InitialBookingCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "booking");

            migrationBuilder.CreateTable(
                name: "event_sale_windows",
                schema: "booking",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    sale_start_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sale_end_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    event_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_sale_windows", x => x.event_id);
                    table.CheckConstraint("ck_event_sale_windows_dates", "sale_start_at < sale_end_at AND sale_end_at <= event_date");
                });

            migrationBuilder.CreateTable(
                name: "orders",
                schema: "booking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orders", x => x.id);
                    table.CheckConstraint("ck_orders_total_amount_non_negative", "total_amount >= 0");
                });

            migrationBuilder.CreateTable(
                name: "event_seats",
                schema: "booking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_tier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    row_label = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    seat_number = table.Column<int>(type: "integer", nullable: false),
                    tier_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    held_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    current_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_seats", x => x.id);
                    table.CheckConstraint("ck_event_seats_state_invariant", "(status = 'Available' AND owner_user_id IS NULL AND held_until IS NULL AND current_order_id IS NULL) OR (status = 'Held' AND owner_user_id IS NOT NULL AND held_until IS NOT NULL AND current_order_id IS NOT NULL) OR (status = 'Sold' AND owner_user_id IS NOT NULL AND held_until IS NULL AND current_order_id IS NOT NULL)");
                    table.CheckConstraint("ck_event_seats_unit_price_non_negative", "unit_price >= 0");
                    table.ForeignKey(
                        name: "fk_event_seats_orders_current_order_id",
                        column: x => x.current_order_id,
                        principalSchema: "booking",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_items",
                schema: "booking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    seat_label = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tier_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_items", x => x.id);
                    table.CheckConstraint("ck_order_items_unit_price_non_negative", "unit_price >= 0");
                    table.ForeignKey(
                        name: "fk_order_items_event_seats_event_seat_id",
                        column: x => x.event_seat_id,
                        principalSchema: "booking",
                        principalTable: "event_seats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_order_items_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "booking",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tickets",
                schema: "booking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_seat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    qr_payload = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tickets", x => x.id);
                    table.ForeignKey(
                        name: "fk_tickets_event_seats_event_seat_id",
                        column: x => x.event_seat_id,
                        principalSchema: "booking",
                        principalTable: "event_seats",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tickets_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "booking",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_current_order_id",
                schema: "booking",
                table: "event_seats",
                column: "current_order_id");

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_event_id_seat_id",
                schema: "booking",
                table: "event_seats",
                columns: new[] { "event_id", "seat_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_event_id_section_id_status",
                schema: "booking",
                table: "event_seats",
                columns: new[] { "event_id", "section_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_event_owner_active",
                schema: "booking",
                table: "event_seats",
                columns: new[] { "event_id", "owner_user_id" },
                filter: "status <> 'Available'");

            migrationBuilder.CreateIndex(
                name: "ix_event_seats_held_until_active",
                schema: "booking",
                table: "event_seats",
                column: "held_until",
                filter: "status = 'Held'");

            migrationBuilder.CreateIndex(
                name: "ix_order_items_event_seat_id",
                schema: "booking",
                table: "order_items",
                column: "event_seat_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_items_order_id_event_seat_id",
                schema: "booking",
                table: "order_items",
                columns: new[] { "order_id", "event_seat_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_event_id_status",
                schema: "booking",
                table: "orders",
                columns: new[] { "event_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_pending_expires_at",
                schema: "booking",
                table: "orders",
                column: "expires_at",
                filter: "status = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "ix_orders_user_id_created_at",
                schema: "booking",
                table: "orders",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_tickets_order_id",
                schema: "booking",
                table: "tickets",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_ticket_code",
                schema: "booking",
                table: "tickets",
                column: "ticket_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tickets_user_id_event_id",
                schema: "booking",
                table: "tickets",
                columns: new[] { "user_id", "event_id" });

            migrationBuilder.CreateIndex(
                name: "ux_tickets_active_event_seat",
                schema: "booking",
                table: "tickets",
                column: "event_seat_id",
                unique: true,
                filter: "status <> 'Voided'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_sale_windows",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "order_items",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "tickets",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "event_seats",
                schema: "booking");

            migrationBuilder.DropTable(
                name: "orders",
                schema: "booking");
        }
    }
}
