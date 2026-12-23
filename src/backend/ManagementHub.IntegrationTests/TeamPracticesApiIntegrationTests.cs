using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ManagementHub.IntegrationTests.Helpers;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Abstraction.Commands.Mailers;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Notification;
using ManagementHub.Models.Domain.User;
using ManagementHub.Service;
using ManagementHub.Service.Areas.Teams;
using ManagementHub.Service.Services;
using ManagementHub.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace ManagementHub.IntegrationTests;

public class TeamPracticesApiIntegrationTests
{
	[Fact]
	public async Task InvitationLinks_JoinOnlyOnePracticeAndRejectInvalidOrCancelledInvitations()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var manager = factory.CreateClient();
		using var guest = factory.CreateClient();
		using var anonymous = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Linked practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90,
			timeZone = "Europe/Madrid", repeatUntil = "2027-03-28"
		});
		var ids = (await create.Content.ReadFromJsonAsync<string[]>())!;
		var linkUrl = $"/api/v2/teams/TM_1/practices/{ids[0]}/invitation-link";
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(linkUrl, null)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await guest.PostAsync(linkUrl, null)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync($"/api/v2/teams/TM_2/practices/{ids[0]}/invitation-link", null)).StatusCode);
		var response = await manager.PostAsync(linkUrl, null);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var link = (await response.Content.ReadFromJsonAsync<PracticeInvitationLinkResponse>())!;
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v2/practices/{ids[0]}")).StatusCode);
		var request = new { token = link.Token };
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v2/practices/join", request)).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/v2/practices/join", new { token = "invalid" })).StatusCode);
		var joined = await guest.PostAsJsonAsync("/api/v2/practices/join", request);
		Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
		var practice = await joined.Content.ReadFromJsonAsync<JsonElement>();
		Assert.True(practice.GetProperty("isGuest").GetBoolean());
		Assert.Equal(ids[0], practice.GetProperty("id").GetString());
		Assert.Equal(HttpStatusCode.OK, (await guest.PostAsJsonAsync("/api/v2/practices/join", request)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v2/practices/{ids[1]}")).StatusCode);
		using var scope = factory.Services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
		Assert.Equal(1, await db.TeamPracticeGuests.CountAsync());
		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v2/teams/TM_1/practices/{ids[0]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.PostAsJsonAsync("/api/v2/practices/join", request)).StatusCode);
	}

	[Fact]
	public async Task InvitationLinks_RejectExpiredTokensAndRevokedManagers()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var manager = factory.CreateClient();
		using var guest = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90, timeZone = "Europe/Madrid"
		});
		var id = (await create.Content.ReadFromJsonAsync<string[]>())![0];
		var response = await manager.PostAsync($"/api/v2/teams/TM_1/practices/{id}/invitation-link", null);
		var link = (await response.Content.ReadFromJsonAsync<PracticeInvitationLinkResponse>())!;
		using var scope = factory.Services.CreateScope();
		var protector = scope.ServiceProvider.GetRequiredService<IPracticeInvitationProtector>();
		Assert.True(protector.TryRead(link.Token, out var invitation));
		var expired = protector.Create(invitation!, DateTimeOffset.UtcNow.AddMinutes(-1));
		Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/v2/practices/join", new { token = expired })).StatusCode);
		var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
		db.TeamManagers.RemoveRange(await db.TeamManagers.Where(item => item.TeamId == 1).ToListAsync());
		await db.SaveChangesAsync();
		Assert.Equal(HttpStatusCode.NotFound, (await guest.PostAsJsonAsync("/api/v2/practices/join", new { token = link.Token })).StatusCode);
		Assert.Equal(0, await db.TeamPracticeGuests.CountAsync());
	}

	[Fact]
	public async Task Reminders_ContinuePastFailedBatch()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var manager = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90, timeZone = "Europe/Madrid"
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);

		using var scope = factory.Services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
		var template = await db.TeamPractices.AsNoTracking().SingleAsync();
		var player = await db.Users.AsNoTracking().SingleAsync(user => user.Email == "referee@example.com");
		for (var i = 0; i < 201; i++)
		{
			db.TeamPractices.Add(new TeamPractice
			{
				UniqueId = $"batch-{i}", SeriesId = template.SeriesId, Name = template.Name,
				StartsAt = template.StartsAt, EndsAt = template.EndsAt, TimeZone = template.TimeZone,
				CreatedAt = template.CreatedAt, UpdatedAt = template.UpdatedAt,
				Attendance = new[] { new TeamPracticeAttendance
				{
					UserId = player.Id, ReminderMinutes = 60, RemindByEmail = true, UpdatedAt = template.UpdatedAt
				} }
			});
		}
		await db.SaveChangesAsync();
		var email = scope.ServiceProvider.GetRequiredService<RecordingPracticeEmail>();
		email.FailRemaining = 200;
		var command = scope.ServiceProvider.GetRequiredService<IProcessPracticeRemindersCommand>();
		await Assert.ThrowsAsync<InvalidOperationException>(() =>
			command.ExecuteAsync(new DateTime(2027, 3, 21, 8, 0, 0, DateTimeKind.Utc), default));
		Assert.Single(email.Recipients);
	}

	[Fact]
	public async Task Reminders_AreDueOnceAndSkipRevokedGuests()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var manager = factory.CreateClient();
		using var player = factory.CreateClient();
		using var guest = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(player, "referee@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90, timeZone = "Europe/Madrid"
		});
		var practiceId = (await create.Content.ReadFromJsonAsync<string[]>())![0];
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PostAsJsonAsync(
			$"/api/v2/teams/TM_1/practices/{practiceId}/guests", new { email = "ngb_admin@example.com" })).StatusCode);
		var reminder = new { reminderMinutes = 60, remindByEmail = true, remindInApp = true };
		Assert.Equal(HttpStatusCode.NoContent, (await player.PutAsJsonAsync($"/api/v2/practices/{practiceId}/reminder", reminder)).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync($"/api/v2/practices/{practiceId}/reminder", reminder)).StatusCode);

		using var scope = factory.Services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
		var guestInvitation = await db.TeamPracticeGuests.SingleAsync();
		db.TeamPracticeGuests.Remove(guestInvitation);
		await db.SaveChangesAsync();
		var command = scope.ServiceProvider.GetRequiredService<IProcessPracticeRemindersCommand>();
		var email = scope.ServiceProvider.GetRequiredService<RecordingPracticeEmail>();
		var due = new DateTime(2027, 3, 21, 8, 0, 0, DateTimeKind.Utc);
		await command.ExecuteAsync(due.AddMinutes(-1), default);
		Assert.Empty(email.Recipients);
		Assert.Equal(0, await db.Notifications.CountAsync(n => n.Type == NotificationType.PracticeReminder));

		email.FailNext = true;
		await Assert.ThrowsAsync<InvalidOperationException>(() => command.ExecuteAsync(due, default));
		Assert.Equal(1, await db.Notifications.CountAsync(n => n.Type == NotificationType.PracticeReminder));
		Assert.Empty(email.Recipients);
		await command.ExecuteAsync(due, default);
		Assert.Single(email.Recipients);
		Assert.NotNull((await db.TeamPracticeAttendance.AsNoTracking().SingleAsync(item => item.User.Email == "referee@example.com")).EmailReminderSentAt);
		await command.ExecuteAsync(due, default);
		Assert.Equal(new[] { "referee@example.com" }, email.Recipients);
		Assert.Equal(1, await db.Notifications.CountAsync(n => n.Type == NotificationType.PracticeReminder));

		Assert.Equal(HttpStatusCode.NoContent, (await manager.PutAsJsonAsync($"/api/v2/teams/TM_1/practices/{practiceId}", new
		{
			name = "Rescheduled", date = "2027-03-22", time = "10:00:00", durationMinutes = 90, timeZone = "Europe/Madrid"
		})).StatusCode);
		var rescheduled = await db.TeamPracticeAttendance.AsNoTracking().SingleAsync(item => item.User.Email == "referee@example.com");
		Assert.Null(rescheduled.EmailReminderSentAt);
		Assert.Null(rescheduled.InAppReminderSentAt);
		await command.ExecuteAsync(due, default);
		Assert.Single(email.Recipients);
		await command.ExecuteAsync(due.AddDays(1), default);
		Assert.Equal(2, email.Recipients.Count);
		Assert.Equal(2, await db.Notifications.CountAsync(n => n.Type == NotificationType.PracticeReminder));
		var playerUser = await db.Users.AsNoTracking().SingleAsync(user => user.Email == "referee@example.com");
		var playerId = playerUser.UniqueId is null ? UserIdentifier.FromLegacyUserId(playerUser.Id) : UserIdentifier.Parse(playerUser.UniqueId);
		var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
		var reminderNotification = Assert.Single((await notifications.GetActiveNotificationsAsync(playerId)).Where(item => item.Type == NotificationType.PracticeReminder));
		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v2/teams/TM_1/practices/{practiceId}")).StatusCode);
		Assert.Empty((await notifications.GetActiveNotificationsAsync(playerId)).Where(item => item.Type == NotificationType.PracticeReminder));
		Assert.Null(await notifications.MarkAsReadAsync(playerId, reminderNotification.Id));
		await command.ExecuteAsync(due.AddDays(1), default);
		Assert.Equal(2, email.Recipients.Count);
	}

	[Fact]
	public async Task UpdatePractice_PreservesOccurrenceDataAndLocalDatesAcrossDst()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var anonymous = factory.CreateClient();
		using var manager = factory.CreateClient();
		using var player = factory.CreateClient();
		using var guest = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(player, "referee@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90,
			timeZone = "Europe/Madrid", repeatUntil = "2027-04-11"
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var ids = (await create.Content.ReadFromJsonAsync<string[]>())!;
		Assert.Equal(4, ids.Length);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v2/teams/TM_1/practices/{ids[1]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PostAsJsonAsync(
			$"/api/v2/teams/TM_1/practices/{ids[2]}/guests", new { email = "ngb_admin@example.com" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync(
			$"/api/v2/practices/{ids[2]}/response", new { response = "Maybe" })).StatusCode);

		var updateUrl = $"/api/v2/teams/TM_1/practices/{ids[0]}";
		var update = new
		{
			name = "Updated", location = "Field", date = "2027-03-22", time = "11:00:00",
			durationMinutes = 60, timeZone = "Europe/Madrid", includeFuture = true
		};
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(updateUrl, update)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await player.PutAsJsonAsync(updateUrl, update)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync($"/api/v2/teams/TM_2/practices/{ids[0]}", update)).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync(updateUrl, new
		{
			name = "Updated", date = "2027-03-22", time = "11:00:00", durationMinutes = 60,
			timeZone = "Invalid/Zone", includeFuture = true
		})).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync(updateUrl, new
		{
			name = "Updated", date = "9997-12-30", time = "11:00:00", durationMinutes = 60,
			timeZone = "Europe/Madrid", includeFuture = true
		})).StatusCode);
		var unchanged = await player.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[0]}");
		Assert.Equal("Practice", unchanged.GetProperty("name").GetString());
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PutAsJsonAsync(updateUrl, update)).StatusCode);

		var first = await player.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[0]}");
		var invited = await guest.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[2]}");
		var last = await player.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[3]}");
		Assert.Equal(DateTimeOffset.Parse("2027-03-22T10:00:00Z"), first.GetProperty("startsAt").GetDateTimeOffset());
		Assert.Equal(DateTimeOffset.Parse("2027-04-05T09:00:00Z"), invited.GetProperty("startsAt").GetDateTimeOffset());
		Assert.Equal(DateTimeOffset.Parse("2027-04-12T09:00:00Z"), last.GetProperty("startsAt").GetDateTimeOffset());
		Assert.Equal("Maybe", invited.GetProperty("response").GetString());
		Assert.True(invited.GetProperty("isGuest").GetBoolean());
		Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync($"/api/v2/practices/{ids[1]}")).StatusCode);

		Assert.Equal(HttpStatusCode.NoContent, (await manager.PutAsJsonAsync($"/api/v2/teams/TM_1/practices/{ids[2]}", new
		{
			name = "One practice", date = "2027-04-06", time = "13:15:00", durationMinutes = 75,
			timeZone = "Europe/Madrid", includeFuture = false
		})).StatusCode);
		var edited = await guest.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[2]}");
		var unchangedLast = await player.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[3]}");
		Assert.Equal(DateTimeOffset.Parse("2027-04-06T11:15:00Z"), edited.GetProperty("startsAt").GetDateTimeOffset());
		Assert.Equal("Maybe", edited.GetProperty("response").GetString());
		Assert.Equal(DateTimeOffset.Parse("2027-04-12T09:00:00Z"), unchangedLast.GetProperty("startsAt").GetDateTimeOffset());
	}

	[Fact]
	public async Task CancelPractice_RequiresManagerAndRespectsOccurrenceAndSeriesBoundaries()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var anonymous = factory.CreateClient();
		using var manager = factory.CreateClient();
		using var player = factory.CreateClient();
		using var guest = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(player, "referee@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90,
			timeZone = "Europe/Madrid", repeatUntil = "2027-04-11"
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var ids = (await create.Content.ReadFromJsonAsync<string[]>())!;
		Assert.Equal(4, ids.Length);
		var other = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Other series", date = "2027-04-04", time = "10:00:00", durationMinutes = 90, timeZone = "Europe/Madrid"
		});
		var otherId = (await other.Content.ReadFromJsonAsync<string[]>())![0];

		var url = $"/api/v2/teams/TM_1/practices/{ids[1]}";
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync(url)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await player.DeleteAsync(url)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.DeleteAsync($"/api/v2/teams/TM_2/practices/{ids[1]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PostAsJsonAsync($"{url}/guests", new { email = "ngb_admin@example.com" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync($"/api/v2/practices/{ids[1]}/response", new { response = "Yes" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync(url)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await manager.DeleteAsync(url)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v2/practices/{ids[1]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.PutAsJsonAsync($"/api/v2/practices/{ids[1]}/response", new { response = "No" })).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await player.GetAsync($"/api/v2/practices/{ids[0]}")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await player.GetAsync($"/api/v2/practices/{ids[2]}")).StatusCode);

		using (var scope = factory.Services.CreateScope())
		{
			var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
			var cancelledId = await db.TeamPractices.Where(practice => practice.UniqueId == ids[1]).Select(practice => practice.Id).SingleAsync();
			Assert.True(await db.TeamPracticeGuests.AnyAsync(item => item.PracticeId == cancelledId));
			Assert.True(await db.TeamPracticeAttendance.AnyAsync(item => item.PracticeId == cancelledId));
		}

		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v2/teams/TM_1/practices/{ids[2]}?includeFuture=true")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await player.GetAsync($"/api/v2/practices/{ids[0]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync($"/api/v2/practices/{ids[2]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync($"/api/v2/practices/{ids[3]}")).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await player.GetAsync($"/api/v2/practices/{otherId}")).StatusCode);
	}

	[Theory]
	[InlineData(false, false, 1)]
	[InlineData(true, false, 2)]
	[InlineData(false, true, 3)]
	public async Task UpdatePractice_ScopesChangesAroundSelectedOccurrence(bool includeFuture, bool includeAll, int expectedCount)
	{
		using var factory = new PracticeWebApplicationFactory();
		using var manager = factory.CreateClient();
		using var player = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(player, "referee@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Original", date = "2027-03-21", time = "10:00:00", durationMinutes = 90,
			timeZone = "Europe/Madrid", repeatUntil = "2027-04-11"
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var ids = (await create.Content.ReadFromJsonAsync<string[]>())!;
		var other = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Other series", date = "2027-03-21", time = "10:00:00", durationMinutes = 90, timeZone = "Europe/Madrid"
		});
		var otherId = (await other.Content.ReadFromJsonAsync<string[]>())![0];
		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v2/teams/TM_1/practices/{ids[2]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await player.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "Yes" })).StatusCode);
		var updateUrl = $"/api/v2/teams/TM_1/practices/{ids[1]}";
		var request = new
		{
			name = "Revised", date = "2027-03-29", time = "11:15:00", durationMinutes = 60,
			timeZone = "Europe/Madrid", includeFuture, includeAll
		};
		Assert.Equal(HttpStatusCode.Forbidden, (await player.PutAsJsonAsync(updateUrl, request)).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync(updateUrl, new
		{
			name = "Invalid", date = "2027-03-29", time = "11:15:00", durationMinutes = 60,
			timeZone = "Europe/Madrid", includeFuture = true, includeAll = true
		})).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PutAsJsonAsync(updateUrl, request)).StatusCode);
		var visible = (await player.GetFromJsonAsync<JsonElement[]>("/api/v2/practices"))!;
		Assert.Equal(expectedCount, visible.Count(practice => practice.GetProperty("name").GetString() == "Revised"));
		var anchor = visible.Single(practice => practice.GetProperty("id").GetString() == ids[1]);
		Assert.Equal(DateTimeOffset.Parse("2027-03-29T09:15:00Z"), anchor.GetProperty("startsAt").GetDateTimeOffset());
		var earlier = visible.Single(practice => practice.GetProperty("id").GetString() == ids[0]);
		Assert.Equal(includeAll ? DateTimeOffset.Parse("2027-03-22T10:15:00Z") : DateTimeOffset.Parse("2027-03-21T09:00:00Z"),
			earlier.GetProperty("startsAt").GetDateTimeOffset());
		Assert.Equal("Yes", earlier.GetProperty("response").GetString());
		var later = visible.Single(practice => practice.GetProperty("id").GetString() == ids[3]);
		Assert.Equal(includeAll || includeFuture ? DateTimeOffset.Parse("2027-04-12T09:15:00Z") : DateTimeOffset.Parse("2027-04-11T08:00:00Z"),
			later.GetProperty("startsAt").GetDateTimeOffset());
		Assert.Equal("Other series", visible.Single(practice => practice.GetProperty("id").GetString() == otherId).GetProperty("name").GetString());
		Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync($"/api/v2/practices/{ids[2]}")).StatusCode);
	}

	[Fact]
	public async Task SchedulingAndVisibility_RespectTeamAndIndividualGuestAccess()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var anonymous = factory.CreateClient();
		using var manager = factory.CreateClient();
		using var player = factory.CreateClient();
		using var guest = factory.CreateClient();
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v2/practices")).StatusCode);

		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(player, "referee@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var request = new
		{
			name = "Practice",
			date = "2027-03-21",
			time = "10:00:00",
			durationMinutes = 90,
			timeZone = "Europe/Madrid",
			repeatUntil = "2027-03-28"
		};

		Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync("/api/v2/teams/TM_1/practices", request)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync("/api/v2/teams/TM_2/practices", request)).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90, timeZone = "Not/AZone"
		})).StatusCode);

		var created = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", request);
		Assert.Equal(HttpStatusCode.Created, created.StatusCode);
		var ids = await created.Content.ReadFromJsonAsync<string[]>();
		Assert.NotNull(ids);
		Assert.Equal(2, ids!.Length);
		Assert.NotNull(created.Headers.Location);
		Assert.EndsWith(ids[0], created.Headers.Location!.ToString());
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "Yes" })).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "Yes" })).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await player.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "Invalid" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await player.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "Yes" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await player.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "No" })).StatusCode);

		var playerResponse = await player.GetAsync($"/api/v2/practices/{ids[0]}");
		Assert.Equal(HttpStatusCode.OK, playerResponse.StatusCode);
		var playerPractice = await playerResponse.Content.ReadFromJsonAsync<JsonElement>();
		Assert.False(playerPractice.GetProperty("isGuest").GetBoolean());
		Assert.Equal("No", playerPractice.GetProperty("response").GetString());
		Assert.Equal("Europe/Madrid", playerPractice.GetProperty("timeZone").GetString());
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v2/practices/{ids[0]}")).StatusCode);

		var inviteUrl = $"/api/v2/teams/TM_1/practices/{ids[0]}/guests";
		var invitation = new { email = "ngb_admin@example.com" };
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(inviteUrl, invitation)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync(inviteUrl, invitation)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync($"/api/v2/teams/TM_2/practices/{ids[0]}/guests", invitation)).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsJsonAsync(inviteUrl, new { email = "invalid" })).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await manager.PostAsJsonAsync(inviteUrl, new { email = "missing@example.com" })).StatusCode);
		Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsJsonAsync(inviteUrl, new { email = "referee@example.com" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PostAsJsonAsync(inviteUrl, invitation)).StatusCode);
		Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsJsonAsync(inviteUrl, invitation)).StatusCode);

		var guestResponse = await guest.GetAsync($"/api/v2/practices/{ids[0]}");
		Assert.Equal(HttpStatusCode.OK, guestResponse.StatusCode);
		var guestPractice = await guestResponse.Content.ReadFromJsonAsync<JsonElement>();
		Assert.True(guestPractice.GetProperty("isGuest").GetBoolean());
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v2/practices/{ids[1]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.PutAsJsonAsync($"/api/v2/practices/{ids[1]}/response", new { response = "Maybe" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync($"/api/v2/practices/{ids[0]}/response", new { response = "Maybe" })).StatusCode);
		var updatedGuestPractice = await guest.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[0]}");
		Assert.Equal("Maybe", updatedGuestPractice.GetProperty("response").GetString());
		var reminderUrl = $"/api/v2/practices/{ids[0]}/reminder";
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(reminderUrl, new { reminderMinutes = 60, remindInApp = true })).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.PutAsJsonAsync($"/api/v2/practices/{ids[1]}/reminder", new { reminderMinutes = 60, remindInApp = true })).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await guest.PutAsJsonAsync(reminderUrl, new { reminderMinutes = 30, remindInApp = true })).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await guest.PutAsJsonAsync(reminderUrl, new { reminderMinutes = 60 })).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await guest.PutAsJsonAsync(reminderUrl, new { remindInApp = true })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync(reminderUrl, new { reminderMinutes = 1440, remindByEmail = true, remindInApp = true })).StatusCode);
		var withReminder = await guest.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[0]}");
		Assert.Equal(1440, withReminder.GetProperty("reminderMinutes").GetInt32());
		Assert.True(withReminder.GetProperty("remindByEmail").GetBoolean());
		Assert.True(withReminder.GetProperty("remindInApp").GetBoolean());
		Assert.Equal("Maybe", withReminder.GetProperty("response").GetString());
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync(reminderUrl, new { })).StatusCode);
		var disabledReminder = await guest.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[0]}");
		Assert.False(disabledReminder.GetProperty("remindByEmail").GetBoolean());
		Assert.False(disabledReminder.GetProperty("remindInApp").GetBoolean());
		var visible = await guest.GetFromJsonAsync<JsonElement[]>("/api/v2/practices");
		Assert.Single(visible!);
		Assert.Equal(ids[0], visible![0].GetProperty("id").GetString());

		var attendanceUrl = $"/api/v2/teams/TM_1/practices/{ids[0]}/attendance";
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await player.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/v2/teams/TM_2/practices/{ids[0]}/attendance")).StatusCode);
		var attendance = await manager.GetFromJsonAsync<JsonElement[]>(attendanceUrl);
		Assert.NotNull(attendance);
		Assert.Contains(attendance!, attendee => !attendee.GetProperty("isGuest").GetBoolean() &&
			attendee.TryGetProperty("response", out var response) && response.GetString() == "No");
		Assert.Contains(attendance!, attendee => attendee.GetProperty("isGuest").GetBoolean() &&
			attendee.TryGetProperty("response", out var response) && response.GetString() == "Maybe");
		var otherAttendance = await manager.GetFromJsonAsync<JsonElement[]>($"/api/v2/teams/TM_1/practices/{ids[1]}/attendance");
		Assert.DoesNotContain(otherAttendance!, attendee => attendee.GetProperty("isGuest").GetBoolean());
	}

	[Fact]
	public async Task Attendance_CountsCurrentParticipantsAndKeepsNamesPrivateFromGuests()
	{
		using var factory = new PracticeWebApplicationFactory();
		using var manager = factory.CreateClient();
		using var player = factory.CreateClient();
		using var guest = factory.CreateClient();
		using var anonymous = factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(manager, "team_manager@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(player, "referee@example.com", "password");
		await AuthenticationHelper.AuthenticateAsAsync(guest, "ngb_admin@example.com", "password");
		var create = await manager.PostAsJsonAsync("/api/v2/teams/TM_1/practices", new
		{
			name = "Attendance practice", date = "2027-03-21", time = "10:00:00", durationMinutes = 90,
			timeZone = "Europe/Madrid", repeatUntil = "2027-03-28"
		});
		Assert.Equal(HttpStatusCode.Created, create.StatusCode);
		var ids = (await create.Content.ReadFromJsonAsync<string[]>())!;
		var practiceUrl = $"/api/v2/practices/{ids[0]}";
		var attendanceUrl = $"/api/v2/teams/TM_1/practices/{ids[0]}/attendance";
		var initial = await player.GetFromJsonAsync<JsonElement>(practiceUrl);
		Assert.Equal((0, 0, 0), Counts(initial));
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PostAsJsonAsync(
			$"/api/v2/teams/TM_1/practices/{ids[0]}/guests", new { email = "ngb_admin@example.com" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await manager.PutAsJsonAsync($"{practiceUrl}/response", new { response = "Yes" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await player.PutAsJsonAsync($"{practiceUrl}/response", new { response = "Maybe" })).StatusCode);
		Assert.Equal(HttpStatusCode.NoContent, (await guest.PutAsJsonAsync($"{practiceUrl}/response", new { response = "No" })).StatusCode);
		var guestPractice = await guest.GetFromJsonAsync<JsonElement>(practiceUrl);
		Assert.Equal((1, 1, 1), Counts(guestPractice));
		Assert.False(guestPractice.TryGetProperty("attendees", out _));
		var listed = (await guest.GetFromJsonAsync<JsonElement[]>("/api/v2/practices"))!;
		Assert.Equal((1, 1, 1), Counts(listed[0]));
		Assert.Single(listed);
		var other = await player.GetFromJsonAsync<JsonElement>($"/api/v2/practices/{ids[1]}");
		Assert.Equal((0, 0, 0), Counts(other));
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(attendanceUrl)).StatusCode);
		var attendance = (await player.GetFromJsonAsync<JsonElement[]>(attendanceUrl))!;
		Assert.Contains(attendance, attendee => attendee.GetProperty("isGuest").GetBoolean() && attendee.GetProperty("response").GetString() == "No");
		Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync($"/api/v2/teams/TM_2/practices/{ids[0]}/attendance")).StatusCode);

		using var scope = factory.Services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
		var playerDbId = await db.Users.Where(user => user.Email == "referee@example.com").Select(user => user.Id).SingleAsync();
		db.RefereeTeams.RemoveRange(await db.RefereeTeams.Where(member => member.TeamId == 1 && member.RefereeId == playerDbId).ToListAsync());
		db.TeamPracticeGuests.RemoveRange(await db.TeamPracticeGuests.ToListAsync());
		await db.SaveChangesAsync();
		var current = await manager.GetFromJsonAsync<JsonElement>(practiceUrl);
		Assert.Equal((1, 0, 0), Counts(current));
		Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(attendanceUrl)).StatusCode);
		var currentAttendance = (await manager.GetFromJsonAsync<JsonElement[]>(attendanceUrl))!;
		Assert.Equal(attendance.Length - 2, currentAttendance.Length);
		Assert.DoesNotContain(currentAttendance, attendee =>
			attendee.TryGetProperty("response", out var response) && response.GetString() is "Maybe" or "No");
		Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/v2/teams/TM_1/practices/{ids[0]}")).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(attendanceUrl)).StatusCode);

		static (int Going, int Maybe, int NotGoing) Counts(JsonElement practice) =>
			(practice.GetProperty("goingCount").GetInt32(), practice.GetProperty("maybeCount").GetInt32(), practice.GetProperty("notGoingCount").GetInt32());
	}

	private sealed class PracticeWebApplicationFactory : WebApplicationFactory<Program>
	{
		private readonly SqliteConnection connection = new("DataSource=:memory:");

		public PracticeWebApplicationFactory() => this.connection.Open();

		protected override IHostBuilder CreateHostBuilder() => Program.CreateHostBuilder(Array.Empty<string>());

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			builder.UseEnvironment("Testing");
			builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["Services:UseInMemoryDatabase"] = "true",
				["Services:SeedDatabaseWithTestData"] = "true",
				["Services:UseInMemoryJobSystem"] = "true",
				["Services:UseLocalFilesystemBlobStorage"] = "true",
				["Services:UseDebugMailer"] = "true",
				["Services:AdditionalSeedReferees"] = "0",
				["Services:AdditionalSeedTeamInvites"] = "0",
				["Services:AdditionalSeedTransfers"] = "0",
			}));
			builder.ConfigureServices(services =>
			{
				services.RemoveAll<DbContextOptions<ManagementHubDbContext>>();
				services.AddDbContext<ManagementHubDbContext>(options => options.UseSqlite(this.connection));
				services.RemoveAll<ISendPracticeReminderEmail>();
				services.AddSingleton<RecordingPracticeEmail>();
				services.AddSingleton<ISendPracticeReminderEmail>(provider => provider.GetRequiredService<RecordingPracticeEmail>());
			});
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if (disposing) this.connection.Dispose();
		}
	}

	private sealed class RecordingPracticeEmail : ISendPracticeReminderEmail
	{
		public List<string> Recipients { get; } = new();
		public bool FailNext { get; set; }
		public int FailRemaining { get; set; }

		public Task SendAsync(string email, string practiceName, string teamName, DateTime localStart, string timeZone, System.Threading.CancellationToken cancellationToken)
		{
			if (this.FailNext)
			{
				this.FailNext = false;
				throw new InvalidOperationException("Simulated email failure");
			}
			if (this.FailRemaining > 0)
			{
				this.FailRemaining--;
				throw new InvalidOperationException("Simulated email failure");
			}
			this.Recipients.Add(email);
			return Task.CompletedTask;
		}
	}
}
