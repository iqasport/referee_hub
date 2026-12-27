using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using ManagementHub.Models.Abstraction.Contexts.Providers;
using ManagementHub.Models.Domain.Language;
using ManagementHub.Models.Domain.Tests;
using ManagementHub.Models.Domain.Tests.Policies;
using ManagementHub.Models.Domain.User;
using ManagementHub.Service.Areas.Tests;
using ManagementHub.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace ManagementHub.UnitTests.Tests;

public class QuestionReportServiceTests
{
	private sealed class RecordingHandler : HttpMessageHandler
	{
		public Uri? Uri { get; private set; }
		public string? Body { get; private set; }
		public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			this.Uri = request.RequestUri;
			this.Body = await request.Content!.ReadAsStringAsync(cancellationToken);
			return new HttpResponseMessage(this.StatusCode);
		}
	}

	private static async Task<(ManagementHubDbContext db, QuestionReportService service, RecordingHandler handler)> CreateAsync(QuestionReportOptions? options = null)
	{
		var db = new ManagementHubDbContext(new DbContextOptionsBuilder<ManagementHubDbContext>()
			.UseSqlite("DataSource=:memory:").Options);
		await db.Database.OpenConnectionAsync();
		await db.Database.EnsureCreatedAsync();
		db.Users.Add(new ManagementHub.Models.Data.User { Id = 1, Email = "test@example.com", EncryptedPassword = "unused" });
		db.Tests.Add(new ManagementHub.Models.Data.Test { Id = 2, Description = "test" });
		db.Questions.Add(new ManagementHub.Models.Data.Question
		{
			Id = 42, TestId = 2, SequenceId = 7, Description = "question", PointsAvailable = 1, UpdatedAt = DateTime.UtcNow
		});
		db.TestAttempts.Add(new ManagementHub.Models.Data.TestAttempt { Id = 3, TestId = 2, RefereeId = 1 });
		await db.SaveChangesAsync();

		var testId = TestIdentifier.FromLegacyTestId(2);
		var testProvider = new Mock<ITestContextProvider>();
		testProvider.Setup(p => p.GetTestAsync(It.IsAny<UserIdentifier>(), testId, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new ManagementHub.Models.Domain.Tests.Test
			{
				TestId = testId,
				Title = "test",
				Description = "test",
				Language = new LanguageIdentifier("es", "ES"),
				AwardedCertifications = new HashSet<Certification>(),
				TimeLimit = TimeSpan.FromMinutes(30),
				PassPercentage = 80,
				QuestionChoicePolicy = new SubsetCountQuestionChoicePolicy { QuestionsCount = 1 }
			});
		var handler = new RecordingHandler();
		options ??= new QuestionReportOptions
		{
			FormId = "form-id", TestIdEntry = "entry.1", QuestionSequenceEntry = "entry.2",
			LanguageEntry = "entry.3", DescriptionEntry = "entry.4"
		};
		return (db, new QuestionReportService(db, testProvider.Object, new HttpClient(handler), Options.Create(options)), handler);
	}

	[Fact]
	public async Task ReportAsync_MapsQuestionAndPostsMetadata()
	{
		var (db, service, handler) = await CreateAsync();
		await using (db)
		{
			var testId = TestIdentifier.FromLegacyTestId(2);
			var result = await service.ReportAsync(UserIdentifier.FromLegacyUserId(1), testId,
				new ReportTestQuestionRequest { QuestionId = 42, Description = " Incorrect wording " }, CancellationToken.None);

			result.Should().BeTrue();
			handler.Uri!.ToString().Should().Be("https://docs.google.com/forms/d/e/form-id/formResponse");
			handler.Body.Should().Contain($"entry.1=test+%28{testId}%29").And.Contain("entry.2=7")
				.And.Contain("entry.3=es-ES").And.Contain("entry.4=Incorrect+wording");
		}
	}

	[Theory]
	[InlineData(2, 42)]
	[InlineData(1, 999)]
	public async Task ReportAsync_RejectsMissingAttemptOrQuestion(long userId, long questionId)
	{
		var (db, service, handler) = await CreateAsync();
		await using (db)
		{
			var result = await service.ReportAsync(UserIdentifier.FromLegacyUserId(userId), TestIdentifier.FromLegacyTestId(2),
				new ReportTestQuestionRequest { QuestionId = questionId, Description = "issue" }, CancellationToken.None);
			result.Should().BeFalse();
			handler.Uri.Should().BeNull();
		}
	}

	[Fact]
	public async Task ReportAsync_RejectsQuestionFromAnotherTest()
	{
		var (db, service, handler) = await CreateAsync();
		await using (db)
		{
			var result = await service.ReportAsync(UserIdentifier.FromLegacyUserId(1), TestIdentifier.FromLegacyTestId(4),
				new ReportTestQuestionRequest { QuestionId = 42, Description = "issue" }, CancellationToken.None);
			result.Should().BeFalse();
			handler.Uri.Should().BeNull();
		}
	}

	[Fact]
	public async Task ReportAsync_PropagatesFormFailures()
	{
		var (db, service, handler) = await CreateAsync();
		await using (db)
		{
			handler.StatusCode = HttpStatusCode.ServiceUnavailable;
			var action = () => service.ReportAsync(UserIdentifier.FromLegacyUserId(1), TestIdentifier.FromLegacyTestId(2),
				new ReportTestQuestionRequest { QuestionId = 42, Description = "issue" }, CancellationToken.None);
			await action.Should().ThrowAsync<HttpRequestException>();
		}
	}

	[Fact]
	public async Task ReportAsync_RejectsInvalidConfiguration()
	{
		var (db, service, handler) = await CreateAsync(new QuestionReportOptions());
		await using (db)
		{
			var action = () => service.ReportAsync(UserIdentifier.FromLegacyUserId(1), TestIdentifier.FromLegacyTestId(2),
				new ReportTestQuestionRequest { QuestionId = 42, Description = "issue" }, CancellationToken.None);
			await action.Should().ThrowAsync<InvalidOperationException>();
			handler.Uri.Should().BeNull();
		}
	}
}
