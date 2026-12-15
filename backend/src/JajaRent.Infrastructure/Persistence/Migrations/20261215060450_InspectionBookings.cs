using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JajaRent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InspectionBookings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Inspection_Currency",
                schema: "jajarent",
                table: "Properties",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Inspection_Fee",
                schema: "jajarent",
                table: "Properties",
                type: "numeric(16,2)",
                precision: 16,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Inspection_Rules",
                schema: "jajarent",
                table: "Properties",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InspectionBooking",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdvertiserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Rules = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    RequestKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionBooking", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionBooking_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "jajarent",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionBooking_Users_AdvertiserId",
                        column: x => x.AdvertiserId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionBooking_Users_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "jajarent",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InspectionCharge",
                schema: "jajarent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    CustomerEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    CheckoutUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionCharge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionCharge_InspectionBooking_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "jajarent",
                        principalTable: "InspectionBooking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionBooking_AdvertiserId",
                schema: "jajarent",
                table: "InspectionBooking",
                column: "AdvertiserId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionBooking_ClientId_RequestKey",
                schema: "jajarent",
                table: "InspectionBooking",
                columns: new[] { "ClientId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionBooking_PropertyId_ScheduledAt",
                schema: "jajarent",
                table: "InspectionBooking",
                columns: new[] { "PropertyId", "ScheduledAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionBooking_Status_ExpiresAt",
                schema: "jajarent",
                table: "InspectionBooking",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionCharge_BookingId",
                schema: "jajarent",
                table: "InspectionCharge",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionCharge_Reference",
                schema: "jajarent",
                table: "InspectionCharge",
                column: "Reference",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionCharge",
                schema: "jajarent");

            migrationBuilder.DropTable(
                name: "InspectionBooking",
                schema: "jajarent");

            migrationBuilder.DropColumn(
                name: "Inspection_Currency",
                schema: "jajarent",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Inspection_Fee",
                schema: "jajarent",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Inspection_Rules",
                schema: "jajarent",
                table: "Properties");
        }
    }
}
