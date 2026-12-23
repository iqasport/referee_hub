using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ManagementHub.Storage.Migrations;

/// <summary>
/// Refreshes the model snapshot using the PostgreSQL provider. The previous snapshot
/// had been generated with SQLite and caused EF Core 10 to report provider-only changes.
/// </summary>
public partial class AlignNpgsqlModelSnapshot : Migration
{
	protected override void Up(MigrationBuilder migrationBuilder)
	{
	}

	protected override void Down(MigrationBuilder migrationBuilder)
	{
	}
}
