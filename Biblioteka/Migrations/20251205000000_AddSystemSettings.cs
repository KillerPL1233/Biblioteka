using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Biblioteka.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaxRentedBooks = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxWaitingPickupBooks = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    MaxTotalBooks = table.Column<int>(type: "int", nullable: false, defaultValue: 7),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                });

            // Wstaw domyślne ustawienia
            migrationBuilder.InsertData(
                table: "SystemSettings",
                columns: new[] { "Id", "MaxRentedBooks", "MaxWaitingPickupBooks", "MaxTotalBooks", "UpdatedAt" },
                values: new object[] { 1, 5, 3, 7, DateTime.UtcNow });

            // Dodaj pole ReturnedAt do tabeli Rentals
            migrationBuilder.AddColumn<DateTime>(
                name: "ReturnedAt",
                table: "Rentals",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReturnedAt",
                table: "Rentals");

            migrationBuilder.DropTable(
                name: "SystemSettings");
        }
    }
}

