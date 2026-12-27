using Hangfire;
using ManagementHub.Models.Abstraction.Commands;

namespace ManagementHub.Service.Jobs;

/// <summary>Schedules and processes opted-in practice reminders.</summary>
public sealed class PracticeReminderJob : BackgroundService
{
	private readonly IServiceScopeFactory scopeFactory;

	public PracticeReminderJob(IServiceScopeFactory scopeFactory) => this.scopeFactory = scopeFactory;

	protected override Task ExecuteAsync(CancellationToken stoppingToken)
	{
		RecurringJob.AddOrUpdate<PracticeReminderJob>(
			"SendPracticeReminders", job => job.SendAsync(CancellationToken.None), Cron.Minutely, TimeZoneInfo.Utc);
		return Task.CompletedTask;
	}

	/// <summary>Send due reminders with a distributed lock across job workers.</summary>
	[DisableConcurrentExecution(600)]
	public async Task SendAsync(CancellationToken cancellationToken)
	{
		using var scope = this.scopeFactory.CreateScope();
		var command = scope.ServiceProvider.GetRequiredService<IProcessPracticeRemindersCommand>();
		await command.ExecuteAsync(DateTime.UtcNow, cancellationToken);
	}
}
