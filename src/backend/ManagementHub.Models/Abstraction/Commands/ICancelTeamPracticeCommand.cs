using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;

namespace ManagementHub.Models.Abstraction.Commands;

public interface ICancelTeamPracticeCommand
{
	public enum Outcome
	{
		Success,
		Forbidden,
		NotFound,
	}

	Task<Outcome> ExecuteAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId, bool includeFuture, CancellationToken cancellationToken);
}
