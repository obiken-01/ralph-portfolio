using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ralphy.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTournaments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The model lost its RefreshTokens -> Users relationship here. The constraint
            // itself is long gone: RemoveRefreshTokenUserForeignKey dropped it.

            migrationBuilder.CreateTable(
                name: "TournamentOrganizers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentOrganizers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tournaments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Venue = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OrganizerId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tournaments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tournaments_TournamentOrganizers_OrganizerId",
                        column: x => x.OrganizerId,
                        principalTable: "TournamentOrganizers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TournamentDivisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Sport = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    DrawType = table.Column<int>(type: "integer", nullable: false),
                    Pairing = table.Column<int>(type: "integer", nullable: false),
                    Scoring = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    GroupCount = table.Column<int>(type: "integer", nullable: false),
                    AdvancePerGroup = table.Column<int>(type: "integer", nullable: false),
                    TeamMin = table.Column<int>(type: "integer", nullable: false),
                    TeamMax = table.Column<int>(type: "integer", nullable: false),
                    BattleDoubles = table.Column<int>(type: "integer", nullable: false),
                    BattleSingles = table.Column<int>(type: "integer", nullable: false),
                    MaxMatchesPerPlayer = table.Column<int>(type: "integer", nullable: false),
                    AllowRepeatPairs = table.Column<bool>(type: "boolean", nullable: false),
                    BattleTieBreak = table.Column<int>(type: "integer", nullable: false),
                    HidePlaces = table.Column<bool>(type: "boolean", nullable: false),
                    DrawStatus = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    TournamentId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentDivisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentDivisions_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TournamentEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TeamName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Seed = table.Column<int>(type: "integer", nullable: true),
                    Lot = table.Column<int>(type: "integer", nullable: true),
                    DivisionId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentEntries_TournamentDivisions_DivisionId",
                        column: x => x.DivisionId,
                        principalTable: "TournamentDivisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TournamentMatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Stage = table.Column<int>(type: "integer", nullable: false),
                    GroupNumber = table.Column<int>(type: "integer", nullable: true),
                    Round = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    HomeEntryId = table.Column<int>(type: "integer", nullable: true),
                    AwayEntryId = table.Column<int>(type: "integer", nullable: true),
                    HomeSource = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    AwaySource = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    IsBye = table.Column<bool>(type: "boolean", nullable: false),
                    WinnerSide = table.Column<int>(type: "integer", nullable: true),
                    Outcome = table.Column<int>(type: "integer", nullable: false),
                    Scores = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LineupsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    DivisionId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentMatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentMatches_TournamentDivisions_DivisionId",
                        column: x => x.DivisionId,
                        principalTable: "TournamentDivisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TournamentMatches_TournamentEntries_AwayEntryId",
                        column: x => x.AwayEntryId,
                        principalTable: "TournamentEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TournamentMatches_TournamentEntries_HomeEntryId",
                        column: x => x.HomeEntryId,
                        principalTable: "TournamentEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TournamentPlayers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Municipality = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Province = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Club = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    DivisionId = table.Column<int>(type: "integer", nullable: false),
                    EntryId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentPlayers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentPlayers_TournamentDivisions_DivisionId",
                        column: x => x.DivisionId,
                        principalTable: "TournamentDivisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TournamentPlayers_TournamentEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "TournamentEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TournamentBattleLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    IsDoubles = table.Column<bool>(type: "boolean", nullable: false),
                    IsDecider = table.Column<bool>(type: "boolean", nullable: false),
                    HomePlayer1Id = table.Column<int>(type: "integer", nullable: true),
                    HomePlayer2Id = table.Column<int>(type: "integer", nullable: true),
                    AwayPlayer1Id = table.Column<int>(type: "integer", nullable: true),
                    AwayPlayer2Id = table.Column<int>(type: "integer", nullable: true),
                    WinnerSide = table.Column<int>(type: "integer", nullable: true),
                    Outcome = table.Column<int>(type: "integer", nullable: false),
                    Scores = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MatchId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentBattleLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentBattleLines_TournamentMatches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "TournamentMatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TournamentBattleLines_TournamentPlayers_AwayPlayer1Id",
                        column: x => x.AwayPlayer1Id,
                        principalTable: "TournamentPlayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TournamentBattleLines_TournamentPlayers_AwayPlayer2Id",
                        column: x => x.AwayPlayer2Id,
                        principalTable: "TournamentPlayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TournamentBattleLines_TournamentPlayers_HomePlayer1Id",
                        column: x => x.HomePlayer1Id,
                        principalTable: "TournamentPlayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TournamentBattleLines_TournamentPlayers_HomePlayer2Id",
                        column: x => x.HomePlayer2Id,
                        principalTable: "TournamentPlayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TournamentBattleLines_AwayPlayer1Id",
                table: "TournamentBattleLines",
                column: "AwayPlayer1Id");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentBattleLines_AwayPlayer2Id",
                table: "TournamentBattleLines",
                column: "AwayPlayer2Id");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentBattleLines_HomePlayer1Id",
                table: "TournamentBattleLines",
                column: "HomePlayer1Id");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentBattleLines_HomePlayer2Id",
                table: "TournamentBattleLines",
                column: "HomePlayer2Id");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentBattleLines_MatchId_Number",
                table: "TournamentBattleLines",
                columns: new[] { "MatchId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TournamentDivisions_TournamentId",
                table: "TournamentDivisions",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentEntries_DivisionId",
                table: "TournamentEntries",
                column: "DivisionId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentMatches_AwayEntryId",
                table: "TournamentMatches",
                column: "AwayEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentMatches_DivisionId",
                table: "TournamentMatches",
                column: "DivisionId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentMatches_HomeEntryId",
                table: "TournamentMatches",
                column: "HomeEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentOrganizers_Email",
                table: "TournamentOrganizers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TournamentPlayers_DivisionId",
                table: "TournamentPlayers",
                column: "DivisionId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentPlayers_EntryId",
                table: "TournamentPlayers",
                column: "EntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Tournaments_OrganizerId",
                table: "Tournaments",
                column: "OrganizerId");

            migrationBuilder.CreateIndex(
                name: "IX_Tournaments_Slug",
                table: "Tournaments",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TournamentBattleLines");

            migrationBuilder.DropTable(
                name: "TournamentMatches");

            migrationBuilder.DropTable(
                name: "TournamentPlayers");

            migrationBuilder.DropTable(
                name: "TournamentEntries");

            migrationBuilder.DropTable(
                name: "TournamentDivisions");

            migrationBuilder.DropTable(
                name: "Tournaments");

            migrationBuilder.DropTable(
                name: "TournamentOrganizers");
        }
    }
}
