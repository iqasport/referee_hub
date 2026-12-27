using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.User;

namespace ManagementHub.Models.Abstraction.Commands;

public interface IUpdatePracticeReminderCommand
{
	public enum Outcome { Success, NotFound, InvalidReminder }

	Task<Outcome> ExecuteAsync(
		PracticeIdentifier practiceId, UserIdentifier userId, int? reminderMinutes,
		bool remindByEmail, bool remindInApp, CancellationToken cancellationToken);
}
