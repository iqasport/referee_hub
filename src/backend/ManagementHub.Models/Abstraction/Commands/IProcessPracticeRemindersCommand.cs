using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManagementHub.Models.Abstraction.Commands;

public interface IProcessPracticeRemindersCommand
{
	Task ExecuteAsync(DateTime utcNow, CancellationToken cancellationToken);
}
