using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Storage;
using ManagementHub.Storage.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace ManagementHub.IntegrationTests;

public class InMemoryDatabaseStartupTests
{
	[Fact]
	public async Task Startup_SharesSeededDatabaseAcrossScopesAndIsolatesHosts()
	{
		await using var seeded = CreateProvider(seedDatabase: true);
		await using var empty = CreateProvider(seedDatabase: false);
		var seededServices = seeded.GetServices<IHostedService>().ToArray();
		var emptyServices = empty.GetServices<IHostedService>().ToArray();
		try
		{
			foreach (var service in seededServices) await service.StartAsync(CancellationToken.None);
			foreach (var service in emptyServices) await service.StartAsync(CancellationToken.None);

			int ngbCount;
			await using (var scope = seeded.CreateAsyncScope())
			{
				var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
				ngbCount = await db.NationalGoverningBodies.CountAsync();
				Assert.True(ngbCount > 0);
			}
			await using (var scope = seeded.CreateAsyncScope())
			{
				var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
				Assert.Equal(ngbCount, await db.NationalGoverningBodies.CountAsync());
				Assert.True(await db.Users.AnyAsync());
			}
			await using (var scope = empty.CreateAsyncScope())
			{
				var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
				Assert.Equal(0, await db.NationalGoverningBodies.CountAsync());
			}
		}
		finally
		{
			foreach (var service in emptyServices.Reverse()) await service.StopAsync(CancellationToken.None);
			foreach (var service in seededServices.Reverse()) await service.StopAsync(CancellationToken.None);
		}
	}

	private static ServiceProvider CreateProvider(bool seedDatabase)
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
		services.AddManagementHubStorage(inMemoryStorage: true, seedDatabase: seedDatabase);
		return services.BuildServiceProvider();
	}
}
