using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Processing.Domain.Practices;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ManagementHub.Storage.Commands.Team;

public sealed class CreateTeamPracticeSeriesCommand : ICreateTeamPracticeSeriesCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;
	private readonly ILogger<CreateTeamPracticeSeriesCommand> logger;

	public CreateTeamPracticeSeriesCommand(
		ManagementHubDbContext dbContext,
		IDatabaseTransactionProvider transactionProvider,
		ILogger<CreateTeamPracticeSeriesCommand> logger)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
		this.logger = logger;
	}

	private static string SanitizeForLog(object value) =>
		value.ToString()?.Replace("\r", string.Empty).Replace("\n", string.Empty) ?? string.Empty;

	public async Task<ICreateTeamPracticeSeriesCommand.Result> ExecuteAsync(
		ICreateTeamPracticeSeriesCommand.Request request, CancellationToken cancellationToken)
	{
		var firstDate = DateOnly.FromDateTime(request.FirstLocalStart);
		var count = ((request.RepeatUntil.DayNumber - firstDate.DayNumber) / 7) + 1;
		if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
			request.Location?.Length > 500 || request.TimeZone is null || request.TimeZone.Id.Length > 100 ||
			request.FirstLocalStart.Kind != DateTimeKind.Unspecified ||
			request.FirstLocalStart.Year < 2 || request.RepeatUntil.Year > 9997 ||
			request.RepeatUntil < firstDate || count > WeeklyPracticeSchedule.MaximumOccurrences ||
			request.Duration <= TimeSpan.Zero)
		{
			return new(ICreateTeamPracticeSeriesCommand.Outcome.InvalidSchedule, Array.Empty<PracticeIdentifier>());
		}

		var starts = WeeklyPracticeSchedule.Create(request.FirstLocalStart, request.RepeatUntil, request.TimeZone);
		if (starts.Any(start => request.Duration > DateTimeOffset.MaxValue - start))
			return new(ICreateTeamPracticeSeriesCommand.Outcome.InvalidSchedule, Array.Empty<PracticeIdentifier>());

		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			var userIds = this.dbContext.Users.AsNoTracking().WithIdentifier(request.ManagerId).Select(user => user.Id);
			var isManager = await this.dbContext.TeamManagers.AsNoTracking().AnyAsync(
				manager => manager.TeamId == request.TeamId.Id && userIds.Contains(manager.UserId),
				cancellationToken);
			if (!isManager)
			{
				this.logger.LogWarning("A non-manager attempted to schedule practices for team {TeamId}", SanitizeForLog(request.TeamId));
				return new ICreateTeamPracticeSeriesCommand.Result(ICreateTeamPracticeSeriesCommand.Outcome.Forbidden, Array.Empty<PracticeIdentifier>());
			}

			var now = DateTime.UtcNow;
			var series = new TeamPracticeSeries { TeamId = request.TeamId.Id, CreatedAt = now };
			var ids = starts.Select(_ => PracticeIdentifier.NewPracticeId()).ToArray();
			for (var index = 0; index < starts.Count; index++)
			{
				series.Practices.Add(new TeamPractice
				{
					UniqueId = ids[index].ToString(),
					Name = request.Name.Trim(),
					Description = request.Description,
					Location = request.Location,
					StartsAt = starts[index].UtcDateTime,
					EndsAt = starts[index].Add(request.Duration).UtcDateTime,
					TimeZone = request.TimeZone.Id,
					CreatedAt = now,
					UpdatedAt = now,
				});
			}

			this.dbContext.TeamPracticeSeries.Add(series);
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			this.logger.LogInformation("Scheduled {PracticeCount} practices for team {TeamId}", ids.Length, SanitizeForLog(request.TeamId));
			return new ICreateTeamPracticeSeriesCommand.Result(ICreateTeamPracticeSeriesCommand.Outcome.Success, ids);
		});
	}
}
