using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Abstraction.Contexts.Providers;
using ManagementHub.Models.Domain.General;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;
using ManagementHub.Service.Authorization;
using ManagementHub.Service.Contexts;
using ManagementHub.Service.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ManagementHub.Service.Areas.Teams;

/// <summary>Private team practices visible to team members, managers and invited guests.</summary>
[ApiController]
[Authorize]
[Route("api/v2")]
[Produces("application/json")]
public sealed class TeamPracticesController : ControllerBase
{
	private readonly ITeamPracticeContextProvider practices;
	private readonly ICreateTeamPracticeSeriesCommand createPractice;
	private readonly IUpdatePracticeResponseCommand updateResponse;
	private readonly IInvitePracticeGuestCommand inviteGuest;
	private readonly ICancelTeamPracticeCommand cancelPractice;
	private readonly IUpdateTeamPracticeCommand updatePractice;
	private readonly IUpdatePracticeReminderCommand updateReminder;
	private readonly IUserContextAccessor currentUser;
	private readonly IPracticeInvitationProtector invitations;

	public TeamPracticesController(
		ITeamPracticeContextProvider practices,
		ICreateTeamPracticeSeriesCommand createPractice,
		IUpdatePracticeResponseCommand updateResponse,
		IInvitePracticeGuestCommand inviteGuest,
		ICancelTeamPracticeCommand cancelPractice,
		IUpdateTeamPracticeCommand updatePractice,
		IUpdatePracticeReminderCommand updateReminder,
		IUserContextAccessor currentUser,
		IPracticeInvitationProtector invitations)
	{
		this.practices = practices;
		this.createPractice = createPractice;
		this.updateResponse = updateResponse;
		this.inviteGuest = inviteGuest;
		this.cancelPractice = cancelPractice;
		this.updatePractice = updatePractice;
		this.updateReminder = updateReminder;
		this.currentUser = currentUser;
		this.invitations = invitations;
	}

	/// <summary>List the practices visible to the current user.</summary>
	[HttpGet("practices")]
	[Tags("Practice")]
	public async Task<ActionResult<IReadOnlyList<PracticeViewModel>>> GetPractices(CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.practices.GetVisibleAsync(user.UserId, null, cancellationToken);
		return this.Ok(result.Select(PracticeViewModel.FromPractice).ToArray());
	}

	/// <summary>Get one visible practice.</summary>
	[HttpGet("practices/{practiceId}")]
	[Tags("Practice")]
	public async Task<ActionResult<PracticeViewModel>> GetPractice([FromRoute] PracticeIdentifier practiceId, CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.practices.GetVisibleAsync(user.UserId, practiceId, cancellationToken);
		return result.Count == 0 ? this.NotFound() : this.Ok(PracticeViewModel.FromPractice(result[0]));
	}

	/// <summary>Set the current user's response to a visible practice.</summary>
	[HttpPut("practices/{practiceId}/response")]
	[Tags("Practice")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UpdatePracticeResponse(
		[FromRoute] PracticeIdentifier practiceId, [FromBody] UpdatePracticeResponseRequest request, CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.updateResponse.ExecuteAsync(practiceId, user.UserId, request.Response!.Value, cancellationToken);
		return result switch
		{
			IUpdatePracticeResponseCommand.Outcome.Success => this.NoContent(),
			IUpdatePracticeResponseCommand.Outcome.NotFound => this.NotFound(),
			IUpdatePracticeResponseCommand.Outcome.InvalidResponse => this.BadRequest("Invalid practice response."),
			_ => throw new InvalidOperationException("Unknown practice response outcome."),
		};
	}

	/// <summary>Set or disable the current user's reminder for one visible practice.</summary>
	[HttpPut("practices/{practiceId}/reminder")]
	[Tags("Practice")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UpdatePracticeReminder(
		[FromRoute] PracticeIdentifier practiceId, [FromBody] UpdatePracticeReminderRequest request, CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.updateReminder.ExecuteAsync(
			practiceId, user.UserId, request.ReminderMinutes, request.RemindByEmail, request.RemindInApp, cancellationToken);
		return result switch
		{
			IUpdatePracticeReminderCommand.Outcome.Success => this.NoContent(),
			IUpdatePracticeReminderCommand.Outcome.NotFound => this.NotFound(),
			IUpdatePracticeReminderCommand.Outcome.InvalidReminder => this.BadRequest("Invalid practice reminder."),
			_ => throw new InvalidOperationException("Unknown practice reminder outcome."),
		};
	}

	/// <summary>Invite an existing Hub user to one practice.</summary>
	[HttpPost("teams/{teamId}/practices/{practiceId}/guests")]
	[Authorize(AuthorizationPolicies.TeamManagerPolicy)]
	[Tags("Practice")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status409Conflict)]
	public async Task<IActionResult> InvitePracticeGuest(
		[FromRoute] TeamIdentifier teamId, [FromRoute] PracticeIdentifier practiceId,
		[FromBody] InvitePracticeGuestRequest request, CancellationToken cancellationToken)
	{
		if (!Email.TryParse(request.Email, out var email)) return this.BadRequest("Invalid email address.");
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.inviteGuest.ExecuteAsync(teamId, practiceId, user.UserId, email, cancellationToken);
		return result switch
		{
			IInvitePracticeGuestCommand.Outcome.Success => this.NoContent(),
			IInvitePracticeGuestCommand.Outcome.Forbidden => this.Forbid(),
			IInvitePracticeGuestCommand.Outcome.NotFound => this.NotFound(),
			IInvitePracticeGuestCommand.Outcome.AlreadyMember => this.Conflict("This user is already a team member or manager."),
			IInvitePracticeGuestCommand.Outcome.AlreadyInvited => this.Conflict("This user is already invited to this practice."),
			_ => throw new InvalidOperationException("Unknown practice invitation outcome."),
		};
	}

	/// <summary>Create a shareable guest invitation that expires when this practice starts.</summary>
	[HttpPost("teams/{teamId}/practices/{practiceId}/invitation-link")]
	[Authorize(AuthorizationPolicies.TeamManagerPolicy)]
	[Tags("PracticeInvitation")]
	[ProducesResponseType(typeof(PracticeInvitationLinkResponse), StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<ActionResult<PracticeInvitationLinkResponse>> CreatePracticeInvitationLink(
		[FromRoute] TeamIdentifier teamId, [FromRoute] PracticeIdentifier practiceId, CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var visible = await this.practices.GetVisibleAsync(user.UserId, practiceId, cancellationToken);
		var practice = visible.SingleOrDefault(item => item.TeamId.Equals(teamId) && item.IsManager && item.StartsAt > DateTimeOffset.UtcNow);
		if (practice is null) return this.NotFound();
		var token = this.invitations.Create(new PracticeInvitation(teamId, practiceId, user.UserId), practice.StartsAt);
		return this.Ok(new PracticeInvitationLinkResponse(token, practice.StartsAt));
	}

	/// <summary>Join one upcoming practice using a shareable invitation.</summary>
	[HttpPost("practices/join")]
	[Tags("Practice")]
	[ProducesResponseType(typeof(PracticeViewModel), StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<ActionResult<PracticeViewModel>> JoinPractice(
		[FromBody] JoinPracticeRequest request, CancellationToken cancellationToken)
	{
		if (!this.invitations.TryRead(request.Token, out var invitation) || invitation is null)
			return this.BadRequest("The invitation is invalid or expired.");
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var outcome = await this.inviteGuest.ExecuteAsync(
			invitation.TeamId, invitation.PracticeId, invitation.ManagerId, user.UserId, cancellationToken);
		if (outcome is IInvitePracticeGuestCommand.Outcome.Forbidden or IInvitePracticeGuestCommand.Outcome.NotFound)
			return this.NotFound("The invitation is no longer available.");
		if (outcome is not (IInvitePracticeGuestCommand.Outcome.Success or IInvitePracticeGuestCommand.Outcome.AlreadyMember or IInvitePracticeGuestCommand.Outcome.AlreadyInvited))
			throw new InvalidOperationException("Unknown practice invitation outcome.");
		var visible = await this.practices.GetVisibleAsync(user.UserId, invitation.PracticeId, cancellationToken);
		return visible.Count == 0 ? this.NotFound() : this.Ok(PracticeViewModel.FromPractice(visible[0]));
	}

	/// <summary>List attendee names and responses for a practice belonging to the current user's team. Guests cannot access names.</summary>
	[HttpGet("teams/{teamId}/practices/{practiceId}/attendance")]
	[Tags("Practice")]
	[ProducesResponseType(typeof(IReadOnlyList<PracticeAttendeeViewModel>), StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<ActionResult<IReadOnlyList<PracticeAttendeeViewModel>>> GetPracticeAttendance(
		[FromRoute] TeamIdentifier teamId, [FromRoute] PracticeIdentifier practiceId, CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.practices.GetAttendanceAsync(teamId, practiceId, user.UserId, cancellationToken);
		return result is null ? this.NotFound() : this.Ok(result.Select(PracticeAttendeeViewModel.FromAttendee).ToArray());
	}

	/// <summary>Cancel one practice, optionally including later occurrences in the same series.</summary>
	[HttpDelete("teams/{teamId}/practices/{practiceId}")]
	[Authorize(AuthorizationPolicies.TeamManagerPolicy)]
	[Tags("Practice")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> CancelPractice(
		[FromRoute] TeamIdentifier teamId, [FromRoute] PracticeIdentifier practiceId,
		[FromQuery] bool includeFuture, CancellationToken cancellationToken)
	{
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.cancelPractice.ExecuteAsync(teamId, practiceId, user.UserId, includeFuture, cancellationToken);
		return result switch
		{
			ICancelTeamPracticeCommand.Outcome.Success => this.NoContent(),
			ICancelTeamPracticeCommand.Outcome.Forbidden => this.Forbid(),
			ICancelTeamPracticeCommand.Outcome.NotFound => this.NotFound(),
			_ => throw new InvalidOperationException("Unknown practice cancellation outcome."),
		};
	}

	/// <summary>Update one practice, this and later occurrences, or every non-cancelled occurrence in its series.</summary>
	[HttpPut("teams/{teamId}/practices/{practiceId}")]
	[Authorize(AuthorizationPolicies.TeamManagerPolicy)]
	[Tags("Practice")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UpdatePractice(
		[FromRoute] TeamIdentifier teamId, [FromRoute] PracticeIdentifier practiceId,
		[FromBody] UpdateTeamPracticeRequest request, CancellationToken cancellationToken)
	{
		if (!TryGetPracticeTimeZone(request.TimeZone, out var zone))
			return this.BadRequest("Unknown or unavailable time zone.");
		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.updatePractice.ExecuteAsync(new IUpdateTeamPracticeCommand.Request(
			teamId, practiceId, user.UserId, request.Name, request.Description, request.Location,
			request.Date!.Value.ToDateTime(request.Time!.Value), zone,
			TimeSpan.FromMinutes(request.DurationMinutes!.Value), request.IncludeFuture, request.IncludeAll), cancellationToken);
		return result switch
		{
			IUpdateTeamPracticeCommand.Outcome.Success => this.NoContent(),
			IUpdateTeamPracticeCommand.Outcome.Forbidden => this.Forbid(),
			IUpdateTeamPracticeCommand.Outcome.NotFound => this.NotFound(),
			IUpdateTeamPracticeCommand.Outcome.InvalidSchedule => this.BadRequest("Invalid practice schedule."),
			_ => throw new InvalidOperationException("Unknown practice update outcome."),
		};
	}

	/// <summary>Schedule a single practice or weekly series for a managed team.</summary>
	[HttpPost("teams/{teamId}/practices")]
	[Authorize(AuthorizationPolicies.TeamManagerPolicy)]
	[Tags("Practice")]
	[ProducesResponseType(typeof(IReadOnlyList<PracticeIdentifier>), StatusCodes.Status201Created)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	public async Task<ActionResult<IReadOnlyList<PracticeIdentifier>>> CreatePractices(
		[FromRoute] TeamIdentifier teamId, [FromBody] CreateTeamPracticeRequest request, CancellationToken cancellationToken)
	{
		if (!TryGetPracticeTimeZone(request.TimeZone, out var zone))
			return this.BadRequest("Unknown or unavailable time zone.");

		var user = await this.currentUser.GetCurrentUserContextAsync();
		var result = await this.createPractice.ExecuteAsync(new ICreateTeamPracticeSeriesCommand.Request(
			teamId, user.UserId, request.Name, request.Description, request.Location,
			request.Date!.Value.ToDateTime(request.Time!.Value),
			request.RepeatUntil ?? request.Date.Value,
			zone,
			TimeSpan.FromMinutes(request.DurationMinutes!.Value)), cancellationToken);

		return result.Status switch
		{
			ICreateTeamPracticeSeriesCommand.Outcome.Success => this.CreatedAtAction(
				nameof(this.GetPractice), new { practiceId = result.PracticeIds[0].ToString() }, result.PracticeIds),
			ICreateTeamPracticeSeriesCommand.Outcome.Forbidden => this.Forbid(),
			ICreateTeamPracticeSeriesCommand.Outcome.InvalidSchedule => this.BadRequest("Invalid practice schedule."),
			_ => throw new InvalidOperationException("Unknown practice scheduling outcome."),
		};
	}

	private static bool TryGetPracticeTimeZone(string id, [NotNullWhen(true)] out TimeZoneInfo? zone)
	{
		if (!TimeZoneInfo.TryFindSystemTimeZoneById(id, out zone)) return false;
		return !TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var ianaId) ||
			TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out zone);
	}
}

/// <summary>A shareable token limited to one practice and its original start time.</summary>
public sealed record PracticeInvitationLinkResponse(string Token, DateTimeOffset ExpiresAt);

/// <summary>Accept a shareable practice invitation as the signed-in user.</summary>
public sealed record JoinPracticeRequest
{
	[Required, MaxLength(2048)]
	public required string Token { get; init; }
}

/// <summary>Details used to schedule one practice or a weekly series.</summary>
public sealed record CreateTeamPracticeRequest
{
	[Required, MaxLength(200)]
	public required string Name { get; init; }
	public string? Description { get; init; }
	[MaxLength(500)]
	public string? Location { get; init; }
	[Required]
	public DateOnly? Date { get; init; }
	[Required]
	public TimeOnly? Time { get; init; }
	[Required, Range(1, int.MaxValue)]
	public int? DurationMinutes { get; init; }
	[Required, MaxLength(100)]
	public required string TimeZone { get; init; }
	public DateOnly? RepeatUntil { get; init; }
}

/// <summary>Updated practice details. Leave both scope flags off for one practice; select only one flag to update later occurrences or the entire series.</summary>
public sealed record UpdateTeamPracticeRequest
{
	[Required, MaxLength(200)]
	public required string Name { get; init; }
	public string? Description { get; init; }
	[MaxLength(500)]
	public string? Location { get; init; }
	[Required]
	public DateOnly? Date { get; init; }
	[Required]
	public TimeOnly? Time { get; init; }
	[Required, Range(1, int.MaxValue)]
	public int? DurationMinutes { get; init; }
	[Required, MaxLength(100)]
	public required string TimeZone { get; init; }
	public bool IncludeFuture { get; init; }
	public bool IncludeAll { get; init; }
}

/// <summary>The current user's response to a practice.</summary>
public sealed record UpdatePracticeResponseRequest
{
	[Required]
	public PracticeResponse? Response { get; init; }
}

/// <summary>Reminder lead time and delivery channels, or null lead time to disable reminders.</summary>
public sealed record UpdatePracticeReminderRequest
{
	public int? ReminderMinutes { get; init; }
	public bool RemindByEmail { get; init; }
	public bool RemindInApp { get; init; }
}

/// <summary>An existing Hub user's email address.</summary>
public sealed record InvitePracticeGuestRequest
{
	[Required, EmailAddress]
	public required string Email { get; init; }
}

/// <summary>An eligible attendee and their response to a practice.</summary>
public sealed record PracticeAttendeeViewModel(
	[property: Required] UserIdentifier UserId,
	string? FirstName,
	string? LastName,
	[property: Required] bool IsGuest,
	PracticeResponse? Response)
{
	public static PracticeAttendeeViewModel FromAttendee(ITeamPracticeContextProvider.Attendee attendee) =>
		new(attendee.UserId, attendee.FirstName, attendee.LastName, attendee.IsGuest, attendee.Response);
}

/// <summary>A practice visible to the current user.</summary>
public sealed record PracticeViewModel(
	[property: Required] PracticeIdentifier Id,
	[property: Required] TeamIdentifier TeamId,
	[property: Required] string TeamName,
	[property: Required] string Name,
	string? Description,
	string? Location,
	[property: Required] DateTimeOffset StartsAt,
	[property: Required] DateTimeOffset EndsAt,
	[property: Required] string TimeZone,
	[property: Required] bool IsGuest,
	[property: Required] bool IsManager,
	PracticeResponse? Response,
	int? ReminderMinutes,
	[property: Required] bool RemindByEmail,
	[property: Required] bool RemindInApp,
	[property: Required] int GoingCount,
	[property: Required] int MaybeCount,
	[property: Required] int NotGoingCount)
{
	public static PracticeViewModel FromPractice(ITeamPracticeContextProvider.Practice practice) =>
		new(practice.Id, practice.TeamId, practice.TeamName, practice.Name, practice.Description,
			practice.Location, practice.StartsAt, practice.EndsAt, practice.TimeZone, practice.IsGuest, practice.IsManager,
			practice.Response, practice.ReminderMinutes, practice.RemindByEmail, practice.RemindInApp,
			practice.GoingCount, practice.MaybeCount, practice.NotGoingCount);
}
