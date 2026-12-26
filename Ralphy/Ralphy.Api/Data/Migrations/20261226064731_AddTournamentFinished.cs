using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ralphy.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentFinished : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FinishedAt",
                table: "Tournaments",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FinishedAt",
                table: "Tournaments");
        }
    }
}
