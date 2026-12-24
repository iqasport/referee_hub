using Microsoft.EntityFrameworkCore.Design;

namespace ManagementHub.Storage;

/// <summary>Creates the PostgreSQL model used for EF migration tooling.</summary>
public sealed class ManagementHubDbContextFactory : IDesignTimeDbContextFactory<ManagementHubDbContext>
{
	public ManagementHubDbContext CreateDbContext(string[] args) => new();
}
