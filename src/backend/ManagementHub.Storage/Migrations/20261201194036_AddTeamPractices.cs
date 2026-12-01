using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ManagementHub.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddTeamPractices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "team_practice_series",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("Sqlite:Autoincrement", true),
                    team_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_practice_series", x => x.id);
                    table.ForeignKey(
                        name: "fk_practice_series_team",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "team_practices",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("Sqlite:Autoincrement", true),
                    unique_id = table.Column<string>(type: "character varying(29)", maxLength: 29, nullable: false),
                    series_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    location = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    starts_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    time_zone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_practices", x => x.id);
                    table.CheckConstraint("ck_practice_time_order", "ends_at > starts_at");
                    table.ForeignKey(
                        name: "fk_team_practices_series",
                        column: x => x.series_id,
                        principalTable: "team_practice_series",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "team_practice_attendance",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("Sqlite:Autoincrement", true),
                    practice_id = table.Column<long>(type: "bigint", nullable: false),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    response = table.Column<int>(type: "integer", nullable: true),
                    reminder_minutes = table.Column<int>(type: "integer", nullable: true),
                    remind_by_email = table.Column<bool>(type: "boolean", nullable: false),
                    remind_in_app = table.Column<bool>(type: "boolean", nullable: false),
                    email_reminder_sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    in_app_reminder_sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_practice_attendance", x => x.id);
                    table.CheckConstraint("ck_practice_reminder", "(reminder_minutes IS NULL AND NOT remind_by_email AND NOT remind_in_app) OR (reminder_minutes IS NOT NULL AND reminder_minutes IN (60, 1440, 10080) AND (remind_by_email OR remind_in_app))");
                    table.CheckConstraint("ck_practice_response", "response IS NULL OR response IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "fk_practice_attendance_practice",
                        column: x => x.practice_id,
                        principalTable: "team_practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_practice_attendance_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "team_practice_guests",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("Sqlite:Autoincrement", true),
                    practice_id = table.Column<long>(type: "bigint", nullable: false),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    invited_by_user_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_practice_guests", x => x.id);
                    table.ForeignKey(
                        name: "fk_practice_guests_invited_by",
                        column: x => x.invited_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_practice_guests_practice",
                        column: x => x.practice_id,
                        principalTable: "team_practices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_practice_guests_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "index_practice_attendance_on_practice_and_user",
                table: "team_practice_attendance",
                columns: new[] { "practice_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_team_practice_attendance_user_id",
                table: "team_practice_attendance",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "index_practice_guests_on_practice_and_user",
                table: "team_practice_guests",
                columns: new[] { "practice_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_team_practice_guests_invited_by_user_id",
                table: "team_practice_guests",
                column: "invited_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_team_practice_guests_user_id",
                table: "team_practice_guests",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_team_practice_series_team_id",
                table: "team_practice_series",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "index_team_practices_on_series_and_start",
                table: "team_practices",
                columns: new[] { "series_id", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "index_team_practices_on_start",
                table: "team_practices",
                column: "starts_at");

            migrationBuilder.CreateIndex(
                name: "index_team_practices_on_unique_id",
                table: "team_practices",
                column: "unique_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "team_practice_attendance");

            migrationBuilder.DropTable(
                name: "team_practice_guests");

            migrationBuilder.DropTable(
                name: "team_practices");

            migrationBuilder.DropTable(
                name: "team_practice_series");

        }
    }
}
