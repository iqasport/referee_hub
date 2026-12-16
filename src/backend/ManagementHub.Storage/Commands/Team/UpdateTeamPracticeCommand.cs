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
		if (!IsValidRequest(request))
			return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;

		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			var sanitizedTeamId = SanitizeForLog(request.TeamId);
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			if (!await this.dbContext.ManagedTeamIds(request.ManagerId).ContainsAsync(request.TeamId.Id, cancellationToken))
			{
				this.logger.LogWarning("A non-manager attempted to update practices for team {TeamId}", sanitizedTeamId);
				return IUpdateTeamPracticeCommand.Outcome.Forbidden;
			}

			var anchor = await this.GetAnchorAsync(request, cancellationToken);
			if (anchor is null) return IUpdateTeamPracticeCommand.Outcome.NotFound;
			if (!TimeZoneInfo.TryFindSystemTimeZoneById(anchor.TimeZone, out var anchorZone))
				return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;

			var practices = await this.GetPracticesAsync(request, anchor, cancellationToken);
			var starts = GetStarts(practices, request, anchor.StartsAt, anchorZone);
			if (starts is null) return IUpdateTeamPracticeCommand.Outcome.InvalidSchedule;

			var now = DateTime.UtcNow;
			var rescheduledIds = new List<long>();
			var rescheduledUniqueIds = new List<string>();
			ApplyUpdates(practices, starts, request, now, rescheduledIds, rescheduledUniqueIds);
			if (rescheduledIds.Count > 0)
				await this.ResetRemindersAsync(rescheduledIds, rescheduledUniqueIds, now, cancellationToken);
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			this.logger.LogInformation("Updated {PracticeCount} practices for team {TeamId}", practices.Count, sanitizedTeamId);
			return IUpdateTeamPracticeCommand.Outcome.Success;
		});
	}

	private Task<PracticeAnchor?> GetAnchorAsync(IUpdateTeamPracticeCommand.Request request, CancellationToken cancellationToken)
	{
		var uniqueId = request.PracticeId.ToString();
		return this.dbContext.TeamPractices.AsNoTracking()
			.Where(practice => practice.UniqueId == uniqueId && practice.Series.TeamId == request.TeamId.Id && practice.CancelledAt == null)
			.Select(practice => new PracticeAnchor(practice.Id, practice.SeriesId, practice.StartsAt, practice.TimeZone))
			.SingleOrDefaultAsync(cancellationToken);
	}

	private Task<List<TeamPractice>> GetPracticesAsync(
		IUpdateTeamPracticeCommand.Request request, PracticeAnchor anchor, CancellationToken cancellationToken) =>
		this.dbContext.TeamPractices
			.Where(practice => practice.CancelledAt == null &&
				(request.IncludeFuture || request.IncludeAll
					? practice.SeriesId == anchor.SeriesId && (request.IncludeAll || practice.StartsAt >= anchor.StartsAt)
					: practice.Id == anchor.Id))
			.OrderBy(practice => practice.StartsAt).ThenBy(practice => practice.Id)
			.ToListAsync(cancellationToken);

	private static bool IsValidRequest(IUpdateTeamPracticeCommand.Request request) =>
		!(string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
			request.Location?.Length > 500 || request.TimeZone is null || request.TimeZone.Id.Length > 100 ||
			request.LocalStart.Kind != DateTimeKind.Unspecified ||
			request.LocalStart.Year < 2 || request.LocalStart.Year > 9997 || request.Duration <= TimeSpan.Zero ||
			(request.IncludeFuture && request.IncludeAll));

	private static List<DateTimeOffset>? GetStarts(
		List<TeamPractice> practices, IUpdateTeamPracticeCommand.Request request, DateTime anchorStart, TimeZoneInfo anchorZone)
	{
		var anchorDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(anchorStart, DateTimeKind.Utc), anchorZone));
		var newFirstDate = DateOnly.FromDateTime(request.LocalStart);
		var starts = new List<DateTimeOffset>(practices.Count);
		foreach (var practice in practices)
		{
			if (!TimeZoneInfo.TryFindSystemTimeZoneById(practice.TimeZone, out var oldZone)) return null;
			var oldDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(practice.StartsAt, DateTimeKind.Utc), oldZone));
			var dayNumber = newFirstDate.DayNumber + oldDate.DayNumber - anchorDate.DayNumber;
			if (dayNumber < DateOnly.MinValue.DayNumber || dayNumber > DateOnly.MaxValue.DayNumber) return null;
			var date = DateOnly.FromDayNumber(dayNumber);
			if (date.Year < 2 || date.Year > 9997) return null;
			var localStart = date.ToDateTime(TimeOnly.FromDateTime(request.LocalStart));
			var start = WeeklyPracticeSchedule.Create(localStart, date, request.TimeZone)[0];
			if (request.Duration > DateTimeOffset.MaxValue - start) return null;
			starts.Add(start);
		}
		return starts;
	}

	private static void ApplyUpdates(
		List<TeamPractice> practices, List<DateTimeOffset> starts, IUpdateTeamPracticeCommand.Request request,
		DateTime now, List<long> rescheduledIds, List<string> rescheduledUniqueIds)
	{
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
	}

	private async Task ResetRemindersAsync(
		List<long> rescheduledIds, List<string> rescheduledUniqueIds, DateTime now, CancellationToken cancellationToken)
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

	private sealed record PracticeAnchor(long Id, long SeriesId, DateTime StartsAt, string TimeZone);
	private static string SanitizeForLog(object? value)
	{
		var text = value?.ToString() ?? string.Empty;
		return text.Replace("\r", string.Empty).Replace("\n", string.Empty);
	}
}
