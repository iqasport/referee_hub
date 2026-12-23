using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage.Commands.Team;

public sealed class UpdatePracticeResponseCommand : IUpdatePracticeResponseCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;

	public UpdatePracticeResponseCommand(ManagementHubDbContext dbContext, IDatabaseTransactionProvider transactionProvider)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
	}

	public async Task<IUpdatePracticeResponseCommand.Outcome> ExecuteAsync(
		PracticeIdentifier practiceId, UserIdentifier userId, PracticeResponse response, CancellationToken cancellationToken)
	{
		if (!Enum.IsDefined(response)) return IUpdatePracticeResponseCommand.Outcome.InvalidResponse;

		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			var uniqueId = practiceId.ToString();
			var practiceDbId = await this.dbContext.VisibleTo(userId)
				.Where(practice => practice.UniqueId == uniqueId && practice.CancelledAt == null)
				.Select(practice => (long?)practice.Id).SingleOrDefaultAsync(cancellationToken);
			if (!practiceDbId.HasValue) return IUpdatePracticeResponseCommand.Outcome.NotFound;

			var userDbId = await this.dbContext.Users.AsNoTracking().WithIdentifier(userId)
				.Select(user => user.Id).SingleAsync(cancellationToken);
			var attendance = await this.dbContext.TeamPracticeAttendance
				.SingleOrDefaultAsync(item => item.PracticeId == practiceDbId && item.UserId == userDbId, cancellationToken);
			if (attendance is null)
			{
				attendance = new TeamPracticeAttendance { PracticeId = practiceDbId.Value, UserId = userDbId };
				this.dbContext.TeamPracticeAttendance.Add(attendance);
			}
			attendance.Response = response;
			attendance.UpdatedAt = DateTime.UtcNow;
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			return IUpdatePracticeResponseCommand.Outcome.Success;
		});
	}
}
