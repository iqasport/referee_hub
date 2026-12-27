using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
	public async Task Swagger_ContainsReportAndMultipartLogoContracts()
	{
		using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["Services:UseInMemoryDatabase"] = "true",
				["Services:SeedDatabaseWithTestData"] = "false",
				["Services:UseInMemoryJobSystem"] = "true",
				["Services:UseLocalFilesystemBlobStorage"] = "true",
				["Services:UseDebugMailer"] = "true",
			}));
		});
		using var client = factory.CreateClient();
		using var document = await client.GetFromJsonAsync<JsonDocument>("/swagger/v1/swagger.json");
		var root = document!.RootElement;
		root.GetProperty("paths").GetProperty("/api/v2/referees/me/tests/{testId}/question-reports")
			.GetProperty("post").GetProperty("operationId").GetString().Should().Be("ReportTestQuestion");
		root.GetProperty("components").GetProperty("schemas").GetProperty("FeatureGates")
			.GetProperty("properties").TryGetProperty("isQuestionReportingEnabled", out _).Should().BeTrue();
		root.GetProperty("paths").GetProperty("/api/v2/Teams/{teamId}/logo").GetProperty("put")
			.GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data")
			.GetProperty("schema").GetProperty("properties").GetProperty("logoBlob")
			.GetProperty("format").GetString().Should().Be("binary");
		var transferParameters = root.GetProperty("paths")
			.GetProperty("/api/v2/Ngbs/{ngb}/transfers/{invitationId}/approve")
			.GetProperty("post").GetProperty("parameters");
		foreach (var parameter in transferParameters.EnumerateArray())
		{
			if (parameter.GetProperty("name").GetString() == "invitationId")
			{
				parameter.GetProperty("schema").GetProperty("type").GetString().Should().Be("string");
				return;
			}
		}
		throw new System.InvalidOperationException("The transfer invitation ID parameter is missing from Swagger.");
	}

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
