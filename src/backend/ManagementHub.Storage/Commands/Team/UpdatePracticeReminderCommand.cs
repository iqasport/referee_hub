using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.User;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage.Commands.Team;

public sealed class UpdatePracticeReminderCommand : IUpdatePracticeReminderCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;

	public UpdatePracticeReminderCommand(ManagementHubDbContext dbContext, IDatabaseTransactionProvider transactionProvider)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
	}

	public async Task<IUpdatePracticeReminderCommand.Outcome> ExecuteAsync(
		PracticeIdentifier practiceId, UserIdentifier userId, int? reminderMinutes,
		bool remindByEmail, bool remindInApp, CancellationToken cancellationToken)
	{
		if (!IsValidReminder(reminderMinutes, remindByEmail, remindInApp))
			return IUpdatePracticeReminderCommand.Outcome.InvalidReminder;

		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			var uniqueId = practiceId.ToString();
			var practiceDbId = await this.dbContext.VisibleTo(userId)
				.Where(practice => practice.UniqueId == uniqueId && practice.CancelledAt == null)
				.Select(practice => (long?)practice.Id).SingleOrDefaultAsync(cancellationToken);
			if (!practiceDbId.HasValue) return IUpdatePracticeReminderCommand.Outcome.NotFound;

			var userDbId = await this.dbContext.Users.AsNoTracking().WithIdentifier(userId)
				.Select(user => user.Id).SingleAsync(cancellationToken);
			var attendance = await this.dbContext.TeamPracticeAttendance
				.SingleOrDefaultAsync(item => item.PracticeId == practiceDbId && item.UserId == userDbId, cancellationToken);
			if (attendance is null)
			{
				attendance = new TeamPracticeAttendance { PracticeId = practiceDbId.Value, UserId = userDbId };
				this.dbContext.TeamPracticeAttendance.Add(attendance);
			}
			ApplyReminder(attendance, reminderMinutes, remindByEmail, remindInApp);
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			return IUpdatePracticeReminderCommand.Outcome.Success;
		});
	}

	private static bool IsValidReminder(int? reminderMinutes, bool remindByEmail, bool remindInApp) =>
		reminderMinutes is null
			? !remindByEmail && !remindInApp
			: (reminderMinutes == 60 || reminderMinutes == 1440 || reminderMinutes == 10080) && (remindByEmail || remindInApp);

	private static void ApplyReminder(TeamPracticeAttendance attendance, int? reminderMinutes, bool remindByEmail, bool remindInApp)
	{
		if (attendance.ReminderMinutes != reminderMinutes || (!attendance.RemindByEmail && remindByEmail))
			attendance.EmailReminderSentAt = null;
		if (attendance.ReminderMinutes != reminderMinutes || (!attendance.RemindInApp && remindInApp))
			attendance.InAppReminderSentAt = null;
		attendance.ReminderMinutes = reminderMinutes;
		attendance.RemindByEmail = remindByEmail;
		attendance.RemindInApp = remindInApp;
		attendance.UpdatedAt = DateTime.UtcNow;
	}
}
