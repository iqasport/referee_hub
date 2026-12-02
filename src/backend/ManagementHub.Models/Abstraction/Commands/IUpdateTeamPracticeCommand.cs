using System;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;

namespace ManagementHub.Models.Abstraction.Commands;

public interface IUpdateTeamPracticeCommand
{
	public enum Outcome
	{
		Success,
		Forbidden,
		NotFound,
		InvalidSchedule,
	}

	public sealed record Request(
		TeamIdentifier TeamId,
		PracticeIdentifier PracticeId,
		UserIdentifier ManagerId,
		string Name,
		string? Description,
		string? Location,
		DateTime LocalStart,
		TimeZoneInfo TimeZone,
		TimeSpan Duration,
		bool IncludeFuture,
		bool IncludeAll = false);

	Task<Outcome> ExecuteAsync(Request request, CancellationToken cancellationToken);
}
