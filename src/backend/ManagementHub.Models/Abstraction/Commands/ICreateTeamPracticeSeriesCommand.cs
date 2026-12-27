using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;

namespace ManagementHub.Models.Abstraction.Commands;

public interface ICreateTeamPracticeSeriesCommand
{
	public enum Outcome
	{
		Success,
		Forbidden,
		InvalidSchedule,
	}

	public sealed record Request(
		TeamIdentifier TeamId,
		UserIdentifier ManagerId,
		string Name,
		string? Description,
		string? Location,
		DateTime FirstLocalStart,
		DateOnly RepeatUntil,
		TimeZoneInfo TimeZone,
		TimeSpan Duration);

	public sealed record Result(Outcome Status, IReadOnlyList<PracticeIdentifier> PracticeIds);

	Task<Result> ExecuteAsync(Request request, CancellationToken cancellationToken);
}
