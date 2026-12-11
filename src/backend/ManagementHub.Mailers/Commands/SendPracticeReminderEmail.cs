using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using FluentEmail.Core;
using ManagementHub.Mailers.Configuration;
using ManagementHub.Models.Abstraction.Commands.Mailers;
using Microsoft.Extensions.Options;

namespace ManagementHub.Mailers.Commands;

internal sealed class SendPracticeReminderEmail : ISendPracticeReminderEmail
{
	private readonly IFluentEmailFactory emailFactory;
	private readonly EmailSenderSettings settings;

	public SendPracticeReminderEmail(IFluentEmailFactory emailFactory, IOptionsSnapshot<EmailSenderSettings> settings)
	{
		this.emailFactory = emailFactory;
		this.settings = settings.Value;
	}

	public async Task SendAsync(
		string email, string practiceName, string teamName, DateTime localStart, string timeZone, CancellationToken cancellationToken)
	{
		var body = $"<p>Reminder: <strong>{WebUtility.HtmlEncode(practiceName)}</strong> for " +
			$"{WebUtility.HtmlEncode(teamName)} starts at {localStart:yyyy-MM-dd HH:mm} ({WebUtility.HtmlEncode(timeZone)}).</p>" +
			"<p>Sign in to the Hub and open Events for details.</p>";
		var response = await this.emailFactory.Create()
			.SetFrom(this.settings.SenderEmail, this.settings.SenderDisplayName)
			.To(email)
			.ReplyTo(this.settings.ReplyToEmail)
			.Subject("Team practice reminder")
			.Body(body, isHtml: true)
			.SendAsync(cancellationToken);
		if (!response.Successful) throw new InvalidOperationException("The practice reminder email could not be sent.");
	}
}
