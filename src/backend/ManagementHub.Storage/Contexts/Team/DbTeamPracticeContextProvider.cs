using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Contexts.Providers;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage.Contexts.Team;

public sealed class DbTeamPracticeContextProvider : ITeamPracticeContextProvider
{
	private readonly ManagementHubDbContext dbContext;

	public DbTeamPracticeContextProvider(ManagementHubDbContext dbContext) => this.dbContext = dbContext;

	public async Task<IReadOnlyList<ITeamPracticeContextProvider.Practice>> GetVisibleAsync(
		UserIdentifier userId, PracticeIdentifier? practiceId, CancellationToken cancellationToken)
	{
		var managedTeams = this.dbContext.ManagedTeamIds(userId);
		var memberTeams = this.dbContext.MemberTeamIds(userId);
		var userIds = this.dbContext.Users.AsNoTracking().WithIdentifier(userId).Select(user => user.Id);
		var query = this.dbContext.VisibleTo(userId).Where(practice => practice.CancelledAt == null);
		if (practiceId.HasValue)
		{
			var uniqueId = practiceId.Value.ToString();
			query = query.Where(practice => practice.UniqueId == uniqueId);
		}

		var practices = await query.OrderBy(practice => practice.StartsAt).ThenBy(practice => practice.Id)
			.Select(practice => new
			{
				practice.UniqueId,
				practice.Series.TeamId,
				TeamName = practice.Series.Team.Name,
				practice.Name,
				practice.Description,
				practice.Location,
				practice.StartsAt,
				practice.EndsAt,
				practice.TimeZone,
				IsManager = managedTeams.Contains(practice.Series.TeamId),
				IsMember = memberTeams.Contains(practice.Series.TeamId),
				Response = practice.Attendance.Where(attendance => userIds.Contains(attendance.UserId))
					.Select(attendance => attendance.Response).FirstOrDefault(),
			}).ToListAsync(cancellationToken);

		return practices.Select(practice => new ITeamPracticeContextProvider.Practice(
			PracticeIdentifier.Parse(practice.UniqueId),
			new TeamIdentifier(practice.TeamId),
			practice.TeamName,
			practice.Name,
			practice.Description,
			practice.Location,
			new DateTimeOffset(DateTime.SpecifyKind(practice.StartsAt, DateTimeKind.Utc)),
			new DateTimeOffset(DateTime.SpecifyKind(practice.EndsAt, DateTimeKind.Utc)),
			practice.TimeZone,
			!practice.IsManager && !practice.IsMember,
			practice.IsManager,
			practice.Response)).ToArray();
	}
}
