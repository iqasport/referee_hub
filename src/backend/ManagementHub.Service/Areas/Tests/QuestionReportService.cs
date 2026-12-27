using System.Globalization;
using System.Text.RegularExpressions;
using ManagementHub.Models.Abstraction.Contexts.Providers;
using ManagementHub.Models.Domain.Tests;
using ManagementHub.Models.Domain.User;
using ManagementHub.Storage;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ManagementHub.Service.Areas.Tests;

public interface IQuestionReportService
{
	Task<bool> ReportAsync(UserIdentifier userId, TestIdentifier testId, ReportTestQuestionRequest request, CancellationToken cancellationToken);
}

public sealed class QuestionReportService(
	ManagementHubDbContext dbContext,
	ITestContextProvider testProvider,
	HttpClient httpClient,
	IOptions<QuestionReportOptions> options) : IQuestionReportService
{
	public async Task<bool> ReportAsync(UserIdentifier userId, TestIdentifier testId, ReportTestQuestionRequest request, CancellationToken cancellationToken)
	{
		var userIds = dbContext.Users.WithIdentifier(userId).Select(u => u.Id);
		var tests = dbContext.Tests.WithIdentifier(testId);
		var question = await dbContext.Questions.AsNoTracking()
			.Where(q => q.Id == request.QuestionId && tests.Any(t => t.Id == q.TestId)
				&& dbContext.TestAttempts.Any(a => a.TestId == q.TestId && a.RefereeId != null && userIds.Contains(a.RefereeId.Value)))
			.Select(q => new { q.SequenceId })
			.SingleOrDefaultAsync(cancellationToken);

		if (question == null)
			return false;

		var test = await testProvider.GetTestAsync(userId, testId, cancellationToken);
		var settings = options.Value;
		var entries = new[] { settings.TestIdEntry, settings.QuestionSequenceEntry, settings.LanguageEntry, settings.DescriptionEntry };
		if (!Regex.IsMatch(settings.FormId, @"^[A-Za-z0-9_-]+$")
			|| entries.Any(entry => !Regex.IsMatch(entry, @"^entry\.[0-9]+$"))
			|| entries.Distinct().Count() != entries.Length)
			throw new InvalidOperationException("Question report Google Form configuration is missing or invalid.");

		using var content = new FormUrlEncodedContent(new Dictionary<string, string>
		{
			[settings.TestIdEntry] = $"{test.Title} ({testId})",
			[settings.QuestionSequenceEntry] = question.SequenceId.ToString(CultureInfo.InvariantCulture),
			[settings.LanguageEntry] = test.Language.ToString(),
			[settings.DescriptionEntry] = request.Description.Trim(),
		});
		using var response = await httpClient.PostAsync($"https://docs.google.com/forms/d/e/{settings.FormId}/formResponse", content, cancellationToken);
		response.EnsureSuccessStatusCode();
		return true;
	}
}
