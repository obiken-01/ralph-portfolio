using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ralphy.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentSignUps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SignUpId",
                table: "TournamentPlayers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SignUpClosesOn",
                table: "TournamentDivisions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SignUpLimit",
                table: "TournamentDivisions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SignUpOpen",
                table: "TournamentDivisions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TournamentSignUps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TeamName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    People = table.Column<string>(type: "text", nullable: false),
                    DivisionId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentSignUps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentSignUps_TournamentDivisions_DivisionId",
                        column: x => x.DivisionId,
                        principalTable: "TournamentDivisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TournamentPlayers_SignUpId",
                table: "TournamentPlayers",
                column: "SignUpId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentSignUps_Code",
                table: "TournamentSignUps",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TournamentSignUps_DivisionId",
                table: "TournamentSignUps",
                column: "DivisionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TournamentPlayers_TournamentSignUps_SignUpId",
                table: "TournamentPlayers",
                column: "SignUpId",
                principalTable: "TournamentSignUps",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TournamentPlayers_TournamentSignUps_SignUpId",
                table: "TournamentPlayers");

            migrationBuilder.DropTable(
                name: "TournamentSignUps");

            migrationBuilder.DropIndex(
                name: "IX_TournamentPlayers_SignUpId",
                table: "TournamentPlayers");

            migrationBuilder.DropColumn(
                name: "SignUpId",
                table: "TournamentPlayers");

            migrationBuilder.DropColumn(
                name: "SignUpClosesOn",
                table: "TournamentDivisions");

            migrationBuilder.DropColumn(
                name: "SignUpLimit",
                table: "TournamentDivisions");

            migrationBuilder.DropColumn(
                name: "SignUpOpen",
                table: "TournamentDivisions");
        }
    }
}
