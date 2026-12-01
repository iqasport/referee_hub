using System.Linq;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage.Extensions;

public static class TeamPracticeQueries
{
	public static IQueryable<TeamPractice> VisibleTo(this ManagementHubDbContext dbContext, UserIdentifier userId)
	{
		var userIds = dbContext.Users.AsNoTracking().WithIdentifier(userId).Select(user => user.Id);
		return dbContext.TeamPractices.AsNoTracking().Where(practice =>
			practice.Series.Team.RefereeTeams.Any(member =>
				member.RefereeId.HasValue &&
				(member.AssociationType == RefereeTeamAssociationType.Player ||
				 member.AssociationType == RefereeTeamAssociationType.Coach ||
				 member.AssociationType == RefereeTeamAssociationType.NationalTeamPlayer) &&
				userIds.Contains(member.RefereeId.Value)) ||
			practice.Series.Team.TeamManagers.Any(manager => userIds.Contains(manager.UserId)) ||
			practice.Guests.Any(guest => userIds.Contains(guest.UserId)));
	}
}
