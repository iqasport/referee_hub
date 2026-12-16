using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using FluentAssertions;
using ManagementHub.IntegrationTests.Helpers;
using ManagementHub.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ManagementHub.IntegrationTests;

public class InMemoryDatabaseIntegrationTests
{
	[Fact]
	public async Task SeededInMemoryDatabase_IsAvailableAcrossRequests()
	{
		using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["Services:UseInMemoryDatabase"] = "true",
				["Services:SeedDatabaseWithTestData"] = "true",
				["Services:UseInMemoryJobSystem"] = "true",
				["Services:UseLocalFilesystemBlobStorage"] = "true",
				["Services:UseDebugMailer"] = "true",
			}));
		});
		using var client = factory.CreateClient();

		await AuthenticationHelper.AuthenticateAsAsync(client, "referee@example.com", "password");
		var response = await client.GetAsync("/api/v2/referees/me");
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}
}
