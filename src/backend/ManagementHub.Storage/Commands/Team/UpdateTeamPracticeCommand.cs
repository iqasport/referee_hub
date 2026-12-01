using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Notification;
using ManagementHub.Processing.Domain.Practices;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ManagementHub.Storage.Commands.Team;

public sealed class UpdateTeamPracticeCommand : IUpdateTeamPracticeCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;
	private readonly ILogger<UpdateTeamPracticeCommand> logger;

	public UpdateTeamPracticeCommand(
		ManagementHubDbContext dbContext, IDatabaseTransactionProvider transactionProvider, ILogger<UpdateTeamPracticeCommand> logger)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
		this.logger = logger;
	}

	public async Task<IUpdateTeamPracticeCommand.Outcome> ExecuteAsync(
		IUpdateTeamPracticeCommand.Request request, CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
			request.Location?.Length > 500 || request.TimeZone is null || request.TimeZone.Id.Length > 100 ||
			request.LocalStart.Kind != DateTimeKind.Unspecified ||
			request.LocalStart.Year < 2 || request.LocalStart.Year > 9997 || request.Duration <= TimeSpan.Zero)
			return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;

		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			if (!await this.dbContext.ManagedTeamIds(request.ManagerId).ContainsAsync(request.TeamId.Id, cancellationToken))
			{
				this.logger.LogWarning("A non-manager attempted to update practices for team {TeamId}", request.TeamId);
				return IUpdateTeamPracticeCommand.Outcome.Forbidden;
			}

			var uniqueId = request.PracticeId.ToString();
			var anchor = await this.dbContext.TeamPractices.AsNoTracking()
				.Where(practice => practice.UniqueId == uniqueId && practice.Series.TeamId == request.TeamId.Id && practice.CancelledAt == null)
				.Select(practice => new { practice.Id, practice.SeriesId, practice.StartsAt, practice.TimeZone })
				.SingleOrDefaultAsync(cancellationToken);
			if (anchor is null) return IUpdateTeamPracticeCommand.Outcome.NotFound;
			if (!TimeZoneInfo.TryFindSystemTimeZoneById(anchor.TimeZone, out var anchorZone))
				return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;

			var practices = await this.dbContext.TeamPractices
				.Where(practice => practice.CancelledAt == null &&
					(request.IncludeFuture
						? practice.SeriesId == anchor.SeriesId && practice.StartsAt >= anchor.StartsAt
						: practice.Id == anchor.Id))
				.OrderBy(practice => practice.StartsAt).ThenBy(practice => practice.Id)
				.ToListAsync(cancellationToken);
			var anchorDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(anchor.StartsAt, DateTimeKind.Utc), anchorZone));
			var newFirstDate = DateOnly.FromDateTime(request.LocalStart);
			var starts = new List<DateTimeOffset>(practices.Count);
			foreach (var practice in practices)
			{
				if (!TimeZoneInfo.TryFindSystemTimeZoneById(practice.TimeZone, out var oldZone))
					return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;
				var oldDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(practice.StartsAt, DateTimeKind.Utc), oldZone));
				var dayNumber = newFirstDate.DayNumber + oldDate.DayNumber - anchorDate.DayNumber;
				if (dayNumber < DateOnly.MinValue.DayNumber || dayNumber > DateOnly.MaxValue.DayNumber)
					return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;
				var date = DateOnly.FromDayNumber(dayNumber);
				if (date.Year < 2 || date.Year > 9997) return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;
				var localStart = date.ToDateTime(TimeOnly.FromDateTime(request.LocalStart));
				var start = WeeklyPracticeSchedule.Create(localStart, date, request.TimeZone)[0];
				if (request.Duration > DateTimeOffset.MaxValue - start)
					return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;
				starts.Add(start);
			}

			var now = DateTime.UtcNow;
			var rescheduledIds = new List<long>();
			var rescheduledUniqueIds = new List<string>();
			for (var index = 0; index < practices.Count; index++)
			{
				var practice = practices[index];
				if (practice.StartsAt != starts[index].UtcDateTime || practice.TimeZone != request.TimeZone.Id)
				{
					rescheduledIds.Add(practice.Id);
					rescheduledUniqueIds.Add(practice.UniqueId);
				}
				practice.Name = request.Name.Trim();
				practice.Description = request.Description;
				practice.Location = request.Location;
				practice.StartsAt = starts[index].UtcDateTime;
				practice.EndsAt = starts[index].Add(request.Duration).UtcDateTime;
				practice.TimeZone = request.TimeZone.Id;
				practice.UpdatedAt = now;
			}
			if (rescheduledIds.Count > 0)
			{
				var attendance = await this.dbContext.TeamPracticeAttendance
					.Where(item => rescheduledIds.Contains(item.PracticeId)).ToListAsync(cancellationToken);
				foreach (var item in attendance)
				{
					item.EmailReminderSentAt = null;
					item.InAppReminderSentAt = null;
				}
				var notifications = await this.dbContext.Notifications
					.Where(notification => notification.Type == NotificationType.PracticeReminder &&
						notification.RelatedEntityType == "Practice" && notification.RelatedEntityId != null &&
						rescheduledUniqueIds.Contains(notification.RelatedEntityId) && notification.ArchivedAt == null)
					.ToListAsync(cancellationToken);
				foreach (var notification in notifications) notification.ArchivedAt = now;
			}
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			this.logger.LogInformation("Updated {PracticeCount} practices for team {TeamId}", practices.Count, request.TeamId);
			return IUpdateTeamPracticeCommand.Outcome.Success;
		});
	}
}
