using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Seats.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    starts_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_events", x => x.id);
                    table.CheckConstraint("events_capacity_valid", "capacity BETWEEN 1 AND 10000");
                    table.CheckConstraint("events_title_valid", "char_length(btrim(title)) BETWEEN 1 AND 150");
                });

            migrationBuilder.CreateTable(
                name: "registrations",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email_normalized = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    owner_session_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registrations", x => x.id);
                    table.CheckConstraint("registrations_cancellation_consistent", "(status = 'CANCELLED' AND cancelled_at IS NOT NULL) OR (status IN ('CONFIRMED', 'WAITLISTED') AND cancelled_at IS NULL)");
                    table.CheckConstraint("registrations_email_valid", "char_length(email_normalized) BETWEEN 3 AND 254 AND email_normalized = btrim(email_normalized)");
                    table.CheckConstraint("registrations_name_valid", "char_length(btrim(name)) BETWEEN 1 AND 100");
                    table.CheckConstraint("registrations_session_hash_valid", "owner_session_hash ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("registrations_status_valid", "status IN ('CONFIRMED', 'WAITLISTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_registrations_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "events_start_order",
                table: "events",
                columns: new[] { "starts_at", "id" });

            migrationBuilder.CreateIndex(
                name: "registrations_event_status_order",
                table: "registrations",
                columns: new[] { "event_id", "status", "id" });

            migrationBuilder.CreateIndex(
                name: "registrations_one_active_email",
                table: "registrations",
                columns: new[] { "event_id", "email_normalized" },
                unique: true,
                filter: "status IN ('CONFIRMED', 'WAITLISTED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "registrations");

            migrationBuilder.DropTable(
                name: "events");
        }
    }
}
