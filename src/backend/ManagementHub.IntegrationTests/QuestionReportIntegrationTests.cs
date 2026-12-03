using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using ManagementHub.IntegrationTests.Helpers;
using ManagementHub.Models.Domain.Tests;
using ManagementHub.Models.Domain.User;
using ManagementHub.Service.Areas.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ManagementHub.IntegrationTests;

public class QuestionReportIntegrationTests : IClassFixture<TestWebApplicationFactory>
{
	private readonly TestWebApplicationFactory factory;
	private static readonly string TestId = TestIdentifier.FromLegacyTestId(2).ToString();

	public QuestionReportIntegrationTests(TestWebApplicationFactory factory) => this.factory = factory;

	private sealed class ReportService : IQuestionReportService
	{
		public ReportTestQuestionRequest? Request { get; private set; }

		public Task<bool> ReportAsync(UserIdentifier userId, TestIdentifier testId, ReportTestQuestionRequest request, CancellationToken cancellationToken)
		{
			this.Request = request;
			return Task.FromResult(true);
		}
	}

	// ConfigureServices replaces registrations for this WebHost-based test factory.
	private HttpClient CreateClient(ReportService service) =>
		this.factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
		{
			services.RemoveAll<IQuestionReportService>();
			services.AddSingleton<IQuestionReportService>(service);
		})).CreateClient();

	[Fact]
	public async Task Report_AuthorizedReferee_SubmitsRequest()
	{
		var service = new ReportService();
		using var client = this.CreateClient(service);
		await AuthenticationHelper.AuthenticateAsAsync(client, "referee@example.com", "password");

		var response = await client.PostAsJsonAsync($"/api/v2/referees/me/tests/{TestId}/question-reports",
			new ReportTestQuestionRequest { QuestionId = 42, Description = "Ambiguous wording" });

		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		service.Request.Should().BeEquivalentTo(new ReportTestQuestionRequest { QuestionId = 42, Description = "Ambiguous wording" });
	}

	[Fact]
	public async Task Report_Anonymous_IsRejected()
	{
		var service = new ReportService();
		using var client = this.CreateClient(service);
		var response = await client.PostAsJsonAsync($"/api/v2/referees/me/tests/{TestId}/question-reports",
			new ReportTestQuestionRequest { QuestionId = 42, Description = "issue" });

		response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
		service.Request.Should().BeNull();
	}

	[Fact]
	public async Task Report_InvalidInput_IsRejected()
	{
		var service = new ReportService();
		using var client = this.CreateClient(service);
		await AuthenticationHelper.AuthenticateAsAsync(client, "referee@example.com", "password");
		var response = await client.PostAsJsonAsync($"/api/v2/referees/me/tests/{TestId}/question-reports",
			new ReportTestQuestionRequest { QuestionId = 0, Description = " " });

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		service.Request.Should().BeNull();
	}
}
