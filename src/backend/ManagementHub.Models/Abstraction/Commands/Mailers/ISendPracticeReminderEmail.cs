using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManagementHub.Models.Abstraction.Commands.Mailers;

public interface ISendPracticeReminderEmail
{
	Task SendAsync(string email, string practiceName, string teamName, DateTime localStart, string timeZone, CancellationToken cancellationToken);
}
