using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ManagementHub.IntegrationTests.Helpers;
using ManagementHub.Service;
using ManagementHub.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ManagementHub.IntegrationTests;

public class TeamPracticesApiIntegrationTests
{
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
		var visible = await guest.GetFromJsonAsync<JsonElement[]>("/api/v2/practices");
		Assert.Single(visible!);
		Assert.Equal(ids[0], visible![0].GetProperty("id").GetString());

		var attendanceUrl = $"/api/v2/teams/TM_1/practices/{ids[0]}/attendance";
		Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync(attendanceUrl)).StatusCode);
		Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync($"/api/v2/teams/TM_2/practices/{ids[0]}/attendance")).StatusCode);
		var attendance = await manager.GetFromJsonAsync<JsonElement[]>(attendanceUrl);
		Assert.NotNull(attendance);
		Assert.Contains(attendance!, attendee => !attendee.GetProperty("isGuest").GetBoolean() &&
			attendee.TryGetProperty("response", out var response) && response.GetString() == "No");
		Assert.Contains(attendance!, attendee => attendee.GetProperty("isGuest").GetBoolean() &&
			attendee.TryGetProperty("response", out var response) && response.GetString() == "Maybe");
		var otherAttendance = await manager.GetFromJsonAsync<JsonElement[]>($"/api/v2/teams/TM_1/practices/{ids[1]}/attendance");
		Assert.DoesNotContain(otherAttendance!, attendee => attendee.GetProperty("isGuest").GetBoolean());
	}

	private sealed class PracticeWebApplicationFactory : WebApplicationFactory<Program>
	{
		private readonly SqliteConnection connection = new("DataSource=:memory:");

		public PracticeWebApplicationFactory() => this.connection.Open();

		protected override IWebHostBuilder CreateWebHostBuilder() => Program.CreateWebHostBuilder(Array.Empty<string>());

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
			});
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if (disposing) this.connection.Dispose();
		}
	}
}
