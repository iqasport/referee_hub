using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Abstraction.Commands.Mailers;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Notification;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NotificationEntity = ManagementHub.Models.Data.Notification;

namespace ManagementHub.Storage.Commands.Team;

public sealed class ProcessPracticeRemindersCommand : IProcessPracticeRemindersCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;
	private readonly ISendPracticeReminderEmail email;
	private readonly ILogger<ProcessPracticeRemindersCommand> logger;

	public ProcessPracticeRemindersCommand(
		ManagementHubDbContext dbContext, IDatabaseTransactionProvider transactionProvider,
		ISendPracticeReminderEmail email, ILogger<ProcessPracticeRemindersCommand> logger)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
		this.email = email;
		this.logger = logger;
	}

	public async Task ExecuteAsync(DateTime utcNow, CancellationToken cancellationToken)
	{
		if (utcNow.Kind != DateTimeKind.Utc) throw new ArgumentException("The reminder time must be UTC.", nameof(utcNow));
		var failed = false;
		long lastId = 0;
		while (true)
		{
			var ids = await this.DueReminders(utcNow).AsNoTracking()
				.Where(item => item.Id > lastId && ((item.RemindInApp && item.InAppReminderSentAt == null) ||
					(item.RemindByEmail && item.EmailReminderSentAt == null)))
				.OrderBy(item => item.Id).Select(item => item.Id).Take(200).ToListAsync(cancellationToken);
			if (ids.Count == 0) break;
			foreach (var id in ids)
			{
				lastId = id;
				cancellationToken.ThrowIfCancellationRequested();
				try
				{
					await this.SendInAppAsync(id, utcNow, cancellationToken);
					this.dbContext.ChangeTracker.Clear();
					await this.SendEmailAsync(id, utcNow, cancellationToken);
					this.dbContext.ChangeTracker.Clear();
				}
				catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				catch (Exception exception)
				{
					this.dbContext.ChangeTracker.Clear();
					this.logger.LogError("Practice reminder delivery failed for attendance {AttendanceId} ({ErrorType})", id, exception.GetType().Name);
					failed = true;
				}
			}
		}
		if (failed) throw new InvalidOperationException("One or more practice reminders could not be delivered.");
	}

	private IQueryable<TeamPracticeAttendance> DueReminders(DateTime now)
	{
		var members = this.dbContext.CurrentPracticeTeamMembers();
		var managers = this.dbContext.TeamManagers.AsNoTracking();
		var guests = this.dbContext.TeamPracticeGuests.AsNoTracking();
		var oneHour = now.AddHours(1);
		var oneDay = now.AddDays(1);
		var oneWeek = now.AddDays(7);
		return this.dbContext.TeamPracticeAttendance.Where(item =>
			item.Practice.CancelledAt == null && item.Practice.StartsAt > now &&
			((item.ReminderMinutes == 60 && item.Practice.StartsAt <= oneHour) ||
			 (item.ReminderMinutes == 1440 && item.Practice.StartsAt <= oneDay) ||
			 (item.ReminderMinutes == 10080 && item.Practice.StartsAt <= oneWeek)) &&
			(members.Any(member => member.TeamId == item.Practice.Series.TeamId && member.RefereeId == item.UserId) ||
			 managers.Any(manager => manager.TeamId == item.Practice.Series.TeamId && manager.UserId == item.UserId) ||
			 guests.Any(guest => guest.PracticeId == item.PracticeId && guest.UserId == item.UserId)));
	}

	private async Task SendInAppAsync(long id, DateTime now, CancellationToken cancellationToken)
	{
		await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			var attendance = await this.DueReminders(now)
				.AsTracking()
				.Include(item => item.Practice).ThenInclude(practice => practice.Series).ThenInclude(series => series.Team)
				.SingleOrDefaultAsync(item => item.Id == id && item.RemindInApp && item.InAppReminderSentAt == null, cancellationToken);
			if (attendance is null) return;
			var localStart = LocalStart(attendance.Practice);
			this.dbContext.Notifications.Add(new NotificationEntity
			{
				UserId = attendance.UserId,
				UniqueId = NotificationIdentifier.NewNotificationId().ToString(),
				Type = NotificationType.PracticeReminder,
				Title = "Upcoming practice",
				Message = $"{attendance.Practice.Name} for {attendance.Practice.Series.Team.Name} starts at {localStart:yyyy-MM-dd HH:mm} ({attendance.Practice.TimeZone}).",
				RelatedEntityId = attendance.Practice.UniqueId,
				RelatedEntityType = "Practice",
				CreatedAt = now,
			});
			attendance.InAppReminderSentAt = now;
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
		});
	}

	private async Task SendEmailAsync(long id, DateTime now, CancellationToken cancellationToken)
	{
		await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			var attendance = await this.DueReminders(now)
				.AsTracking()
				.Include(item => item.User)
				.Include(item => item.Practice).ThenInclude(practice => practice.Series).ThenInclude(series => series.Team)
				.SingleOrDefaultAsync(item => item.Id == id && item.RemindByEmail && item.EmailReminderSentAt == null, cancellationToken);
			if (attendance is null) return;
			await this.email.SendAsync(attendance.User.Email, attendance.Practice.Name, attendance.Practice.Series.Team.Name,
				LocalStart(attendance.Practice), attendance.Practice.TimeZone, cancellationToken);
			attendance.EmailReminderSentAt = now;
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
		});
	}

	private static DateTime LocalStart(TeamPractice practice)
	{
		var zone = TimeZoneInfo.FindSystemTimeZoneById(practice.TimeZone);
		return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(practice.StartsAt, DateTimeKind.Utc), zone);
	}
}
