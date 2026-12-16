using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;

namespace ManagementHub.Models.Abstraction.Contexts.Providers;

public interface ITeamPracticeContextProvider
{
	public sealed record Practice(
		PracticeIdentifier Id,
		TeamIdentifier TeamId,
		string TeamName,
		string Name,
		string? Description,
		string? Location,
		DateTimeOffset StartsAt,
		DateTimeOffset EndsAt,
		string TimeZone,
		bool IsGuest,
		bool IsManager,
		PracticeResponse? Response,
		int? ReminderMinutes,
		bool RemindByEmail,
		bool RemindInApp,
		int GoingCount,
		int MaybeCount,
		int NotGoingCount);

	public sealed record Attendee(UserIdentifier UserId, string? FirstName, string? LastName, bool IsGuest, PracticeResponse? Response);

	Task<IReadOnlyList<Practice>> GetVisibleAsync(UserIdentifier userId, PracticeIdentifier? practiceId, CancellationToken cancellationToken);
	Task<IReadOnlyList<Attendee>?> GetAttendanceAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier userId, CancellationToken cancellationToken);
}
