using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.General;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;

namespace ManagementHub.Models.Abstraction.Commands;

public interface IInvitePracticeGuestCommand
{
	public enum Outcome
	{
		Success,
		Forbidden,
		NotFound,
		AlreadyMember,
		AlreadyInvited,
	}

	Task<Outcome> ExecuteAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId, Email guestEmail, CancellationToken cancellationToken);

	Task<Outcome> ExecuteAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId, UserIdentifier guestId, CancellationToken cancellationToken);
}
