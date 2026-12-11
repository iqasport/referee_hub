using System.Linq;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage.Extensions;

public static class TeamPracticeQueries
{
	public static IQueryable<TeamPracticeAttendance> CurrentPracticeAttendance(this ManagementHubDbContext dbContext)
	{
		var members = dbContext.CurrentPracticeTeamMembers();
		return dbContext.TeamPracticeAttendance.AsNoTracking().Where(attendance =>
			members.Any(member => member.TeamId == attendance.Practice.Series.TeamId && member.RefereeId == attendance.UserId) ||
			dbContext.TeamManagers.Any(manager => manager.TeamId == attendance.Practice.Series.TeamId && manager.UserId == attendance.UserId) ||
			attendance.Practice.Guests.Any(guest => guest.UserId == attendance.UserId));
	}

	public static IQueryable<TeamPractice> VisibleTo(this ManagementHubDbContext dbContext, UserIdentifier userId)
	{
		var userIds = dbContext.Users.AsNoTracking().WithIdentifier(userId).Select(user => user.Id);
		var memberTeamIds = dbContext.MemberTeamIds(userId);
		var managedTeamIds = dbContext.ManagedTeamIds(userId);
		return dbContext.TeamPractices.AsNoTracking().Where(practice =>
			memberTeamIds.Contains(practice.Series.TeamId) ||
			managedTeamIds.Contains(practice.Series.TeamId) ||
			practice.Guests.Any(guest => userIds.Contains(guest.UserId)));
	}

	public static IQueryable<long> MemberTeamIds(this ManagementHubDbContext dbContext, UserIdentifier userId)
	{
		var userIds = dbContext.Users.AsNoTracking().WithIdentifier(userId).Select(user => user.Id);
		return dbContext.CurrentPracticeTeamMembers()
			.Where(member => userIds.Contains(member.RefereeId!.Value))
			.Select(member => member.TeamId!.Value);
	}

	public static IQueryable<RefereeTeam> CurrentPracticeTeamMembers(this ManagementHubDbContext dbContext) =>
		dbContext.RefereeTeams.AsNoTracking()
			.Where(member => member.TeamId.HasValue && member.RefereeId.HasValue &&
				(member.AssociationType == RefereeTeamAssociationType.Player ||
				 member.AssociationType == RefereeTeamAssociationType.Coach ||
				 member.AssociationType == RefereeTeamAssociationType.NationalTeamPlayer));

	public static IQueryable<long> ManagedTeamIds(this ManagementHubDbContext dbContext, UserIdentifier userId)
	{
		var userIds = dbContext.Users.AsNoTracking().WithIdentifier(userId).Select(user => user.Id);
		return dbContext.TeamManagers.AsNoTracking()
			.Where(manager => userIds.Contains(manager.UserId))
			.Select(manager => manager.TeamId);
	}
}
