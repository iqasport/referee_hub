using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;

namespace ManagementHub.Models.Abstraction.Commands;

public interface IUpdatePracticeResponseCommand
{
	public enum Outcome
	{
		Success,
		NotFound,
		InvalidResponse,
	}

	Task<Outcome> ExecuteAsync(PracticeIdentifier practiceId, UserIdentifier userId, PracticeResponse response, CancellationToken cancellationToken);
}
