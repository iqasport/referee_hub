using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ManagementHub.Storage.Commands.Team;

public sealed class CancelTeamPracticeCommand : ICancelTeamPracticeCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;
	private readonly ILogger<CancelTeamPracticeCommand> logger;

	public CancelTeamPracticeCommand(
		ManagementHubDbContext dbContext, IDatabaseTransactionProvider transactionProvider, ILogger<CancelTeamPracticeCommand> logger)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
		this.logger = logger;
	}

	public async Task<ICancelTeamPracticeCommand.Outcome> ExecuteAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId, bool includeFuture, CancellationToken cancellationToken)
	{
		var sanitizedTeamIdForLog = SanitizeForLog(teamId.ToString());
		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			if (!await this.dbContext.ManagedTeamIds(managerId).ContainsAsync(teamId.Id, cancellationToken))
			{
				this.logger.LogWarning("A non-manager attempted to cancel practices for team {TeamId}", sanitizedTeamIdForLog);
				return ICancelTeamPracticeCommand.Outcome.Forbidden;
			}

			var uniqueId = practiceId.ToString();
			var anchor = await this.dbContext.TeamPractices.AsNoTracking()
				.Where(practice => practice.UniqueId == uniqueId && practice.Series.TeamId == teamId.Id && practice.CancelledAt == null)
				.Select(practice => new { practice.Id, practice.SeriesId, practice.StartsAt })
				.SingleOrDefaultAsync(cancellationToken);
			if (anchor is null) return ICancelTeamPracticeCommand.Outcome.NotFound;

			var practices = await this.dbContext.TeamPractices
				.Where(practice => practice.CancelledAt == null &&
					(includeFuture
						? practice.SeriesId == anchor.SeriesId && practice.StartsAt >= anchor.StartsAt
						: practice.Id == anchor.Id))
				.ToListAsync(cancellationToken);
			var now = DateTime.UtcNow;
			foreach (var practice in practices)
			{
				practice.CancelledAt = now;
				practice.UpdatedAt = now;
			}
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			this.logger.LogInformation("Cancelled {PracticeCount} practices for team {TeamId}", practices.Count, sanitizedTeamIdForLog);
			return ICancelTeamPracticeCommand.Outcome.Success;
		});
	}

	private static string SanitizeForLog(string value)
	{
		return value.Replace("\r", string.Empty).Replace("\n", string.Empty);
	}
}
