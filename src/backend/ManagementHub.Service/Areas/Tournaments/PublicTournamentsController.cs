using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Abstraction.Contexts.Providers;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.Tournament;
using ManagementHub.Models.Enums;
using ManagementHub.Models.Exceptions;
using ManagementHub.Serialization.Tournaments;
using ManagementHub.Storage;
using ManagementHub.Storage.Commands.Tournament;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ManagementHub.Service.Areas.Tournaments;

[ApiController]
[AllowAnonymous]
[Route("api/v2/public/tournaments")]
[Produces("application/json")]
public class PublicTournamentsController : ControllerBase
{
	private const string FallbackIndexHtml = """
		<!doctype html>
		<html>
		<head><meta charset="utf-8" /><title>IQA Management Hub</title></head>
		<body><div id="main-app"></div></body>
		</html>
		""";

	private readonly ManagementHubDbContext dbContext;
	private readonly IRefreshPublicTournamentSnapshotCommand refreshPublicTournamentSnapshotCommand;
	private readonly ITournamentContextProvider tournamentContextProvider;
	private readonly ITeamContextProvider teamContextProvider;
	private readonly ILogger<PublicTournamentsController> logger;
	private readonly IWebHostEnvironment webHostEnvironment;

	public PublicTournamentsController(
		ManagementHubDbContext dbContext,
		IRefreshPublicTournamentSnapshotCommand refreshPublicTournamentSnapshotCommand,
		ITournamentContextProvider tournamentContextProvider,
		ITeamContextProvider teamContextProvider,
		ILogger<PublicTournamentsController> logger,
		IWebHostEnvironment webHostEnvironment)
	{
		this.dbContext = dbContext;
		this.refreshPublicTournamentSnapshotCommand = refreshPublicTournamentSnapshotCommand;
		this.tournamentContextProvider = tournamentContextProvider;
		this.teamContextProvider = teamContextProvider;
		this.logger = logger;
		this.webHostEnvironment = webHostEnvironment;
	}

	[HttpGet]
	[Tags("Tournament")]
	[ProducesResponseType(StatusCodes.Status200OK)]
	public async Task<ActionResult<object>> GetPublicTournaments()
	{
		var snapshot = await this.GetSnapshotOrDefaultAsync();
		this.ApplyCacheHeaders(snapshot.UpdatedAt);

		if (this.Request.Headers.IfNoneMatch == this.Response.Headers.ETag)
		{
			return this.StatusCode(StatusCodes.Status304NotModified);
		}

		return this.Ok(await this.MapPublicTournamentsAsync(snapshot.Payload.Tournaments));
	}

	[HttpGet("{tournamentId}")]
	[Tags("Tournament")]
	[ProducesResponseType(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<ActionResult<object>> GetPublicTournamentById([FromRoute] TournamentIdentifier tournamentId)
	{
		var snapshot = await this.GetSnapshotOrDefaultAsync();

		var tournament = snapshot.Payload.Tournaments.FirstOrDefault(t => t.Id == tournamentId);

		if (tournament == null)
		{
			throw new NotFoundException(tournamentId.ToString());
		}

		this.ApplyCacheHeaders(snapshot.UpdatedAt, tournamentId.ToString());

		if (this.Request.Headers.IfNoneMatch == this.Response.Headers.ETag)
		{
			return this.StatusCode(StatusCodes.Status304NotModified);
		}

		return this.Ok(await this.MapPublicTournamentAsync(tournament));
	}

	[HttpGet("{tournamentId}/participants")]
	[Tags("Tournament")]
	[ProducesResponseType(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<ActionResult<PublicTournamentParticipantsViewModel>> GetPublicTournamentParticipants(
		[FromRoute] TournamentIdentifier tournamentId)
	{
		var id = tournamentId.ToString();
		var exists = await this.dbContext.Tournaments
			.AnyAsync(t => t.UniqueId == id && !t.IsPrivate && t.DeletedAt == null, this.HttpContext.RequestAborted);
		if (!exists)
		{
			throw new NotFoundException(id);
		}

		var participants = await this.dbContext.TournamentTeamParticipants
			.Where(p => p.Tournament.UniqueId == id && !p.Tournament.IsPrivate && p.Tournament.DeletedAt == null)
			.Select(p => new
			{
				p.TeamId,
				p.TeamName,
				PlayerCount = p.RosterEntries.Count(entry => entry.Role == RosterRole.Player)
			})
			.ToListAsync(this.HttpContext.RequestAborted);

		var teams = new List<PublicTournamentTeamViewModel>();
		foreach (var participant in participants)
		{
			var teamId = new TeamIdentifier(participant.TeamId);
			teams.Add(new PublicTournamentTeamViewModel
			{
				TeamId = teamId,
				TeamName = participant.TeamName,
				LogoUri = await this.teamContextProvider.GetTeamLogoUriAsync(teamId, this.HttpContext.RequestAborted)
			});
		}

		this.Response.Headers.CacheControl = "no-store";
		return this.Ok(new PublicTournamentParticipantsViewModel
		{
			TeamCount = participants.Count,
			PlayerCount = participants.Sum(p => p.PlayerCount),
			Teams = teams
		});
	}

	[HttpGet("/tournaments/{tournamentId}")]
	[AllowAnonymous]
	[ApiExplorerSettings(IgnoreApi = true)]
	[Produces("text/html")]
	public async Task<IActionResult> GetTournamentSharePage([FromRoute] TournamentIdentifier tournamentId)
	{
		var snapshot = await this.GetSnapshotOrDefaultAsync();
		var tournament = snapshot.Payload.Tournaments.FirstOrDefault(t => t.Id == tournamentId);

		if (tournament == null)
		{
			throw new NotFoundException(tournamentId.ToString());
		}

		var bannerUri = await this.tournamentContextProvider
			.GetTournamentBannerUriAsync(tournament.Id, this.HttpContext.RequestAborted);
		var imageUrl = bannerUri == null
			? this.GetAbsoluteImageUrl(null)
			: this.GetAbsoluteShareBannerUrl(tournament.Id);
		var pageUrl = UriHelper.BuildAbsolute(
			this.Request.Scheme,
			this.Request.Host,
			this.Request.PathBase,
			this.Request.Path);
		var encodedName = WebUtility.HtmlEncode(tournament.Name);
		var encodedDescription = WebUtility.HtmlEncode(tournament.Description);
		var metadata = $"""
			<meta name="description" content="{encodedDescription}" />
			<meta property="og:type" content="website" />
			<meta property="og:title" content="{encodedName}" />
			<meta property="og:description" content="{encodedDescription}" />
			<meta property="og:image" content="{WebUtility.HtmlEncode(imageUrl)}" />
			<meta property="og:url" content="{WebUtility.HtmlEncode(pageUrl)}" />
			<meta name="twitter:card" content="summary_large_image" />
			<meta name="twitter:title" content="{encodedName}" />
			<meta name="twitter:description" content="{encodedDescription}" />
			<meta name="twitter:image" content="{WebUtility.HtmlEncode(imageUrl)}" />
			""";

		var indexFile = this.webHostEnvironment.WebRootFileProvider.GetFileInfo("index.html");
		var html = FallbackIndexHtml;
		if (indexFile.Exists)
		{
			await using var stream = indexFile.CreateReadStream();
			using var reader = new StreamReader(stream);
			html = await reader.ReadToEndAsync(this.HttpContext.RequestAborted);
		}

		var headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
		if (headEnd >= 0)
		{
			html = html.Insert(headEnd, metadata);
		}

		this.Response.Headers.CacheControl = "public,max-age=300,s-maxage=86400,stale-while-revalidate=600";
		return this.Content(html, "text/html; charset=utf-8");
	}

	[HttpGet("/tournaments/{tournamentId}/banner")]
	[AllowAnonymous]
	[ApiExplorerSettings(IgnoreApi = true)]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	public async Task<IActionResult> GetTournamentShareBanner([FromRoute] TournamentIdentifier tournamentId)
	{
		var snapshot = await this.GetSnapshotOrDefaultAsync();
		var tournament = snapshot.Payload.Tournaments.FirstOrDefault(t => t.Id == tournamentId);

		if (tournament == null)
		{
			throw new NotFoundException(tournamentId.ToString());
		}

		var bannerUri = await this.tournamentContextProvider
			.GetTournamentBannerUriAsync(tournament.Id, this.HttpContext.RequestAborted);
		return bannerUri == null
			? this.NotFound()
			: this.Redirect(bannerUri.ToString());
	}

	private string GetAbsoluteImageUrl(Uri? imageUri)
	{
		if (imageUri?.IsAbsoluteUri == true)
		{
			return imageUri.ToString();
		}

		var imagePath = imageUri?.ToString() ?? "/images/logo_long_green.png";
		if (!imagePath.StartsWith('/'))
		{
			imagePath = $"/{imagePath}";
		}

		return UriHelper.BuildAbsolute(this.Request.Scheme, this.Request.Host, this.Request.PathBase, new PathString(imagePath));
	}

	private string GetAbsoluteShareBannerUrl(TournamentIdentifier tournamentId)
	{
		return UriHelper.BuildAbsolute(
			this.Request.Scheme,
			this.Request.Host,
			this.Request.PathBase,
			new PathString($"/tournaments/{tournamentId}/banner"));
	}

	private async Task<IReadOnlyList<TournamentViewModel>> MapPublicTournamentsAsync(
		IReadOnlyList<PublicTournamentSnapshotTournament> tournaments)
	{
		var bannerUrls = await this.tournamentContextProvider.GetTournamentBannerUrisAsync(
			tournaments.Select(tournament => tournament.Id),
			this.HttpContext.RequestAborted);

		return tournaments.Select(tournament => new TournamentViewModel
		{
			Id = tournament.Id,
			Name = tournament.Name,
			Description = tournament.Description,
			StartDate = tournament.StartDate,
			EndDate = tournament.EndDate,
			RegistrationEndsDate = tournament.RegistrationEndsDate,
			Type = tournament.Type,
			Country = tournament.Country,
			City = tournament.City,
			Place = tournament.Place,
			Organizer = tournament.Organizer,
			IsPrivate = false,
			IsRegistrationOpen = tournament.IsRegistrationOpen,
			BannerImageUrl = bannerUrls.TryGetValue(tournament.Id, out var uri) ? uri?.ToString() : null,
			IsCurrentUserInvolved = false,
		}).ToList();
	}

	private async Task<TournamentViewModel> MapPublicTournamentAsync(PublicTournamentSnapshotTournament tournament)
	{
		var bannerUri = await this.tournamentContextProvider
			.GetTournamentBannerUriAsync(tournament.Id, this.HttpContext.RequestAborted);

		return new TournamentViewModel
		{
			Id = tournament.Id,
			Name = tournament.Name,
			Description = tournament.Description,
			StartDate = tournament.StartDate,
			EndDate = tournament.EndDate,
			RegistrationEndsDate = tournament.RegistrationEndsDate,
			Type = tournament.Type,
			Country = tournament.Country,
			City = tournament.City,
			Place = tournament.Place,
			Organizer = tournament.Organizer,
			IsPrivate = false,
			IsRegistrationOpen = tournament.IsRegistrationOpen,
			BannerImageUrl = bannerUri?.ToString(),
			IsCurrentUserInvolved = false,
		};
	}

	private async Task<(Models.Domain.Tournament.PublicTournamentSnapshotPayload Payload, DateTime UpdatedAt)> GetSnapshotOrDefaultAsync()
	{
		var row = await this.TryGetSnapshotRowAsync();

		if (row == null)
		{
			this.logger.LogInformation("Public tournament snapshot was missing; triggering one-time refresh fallback.");
			await this.refreshPublicTournamentSnapshotCommand.RefreshPublicTournamentSnapshot(this.HttpContext.RequestAborted);
			row = await this.TryGetSnapshotRowAsync();
		}

		if (row == null)
		{
			return (new Models.Domain.Tournament.PublicTournamentSnapshotPayload
			{
				GeneratedAtUtc = DateTime.UtcNow,
				Tournaments = Array.Empty<Models.Domain.Tournament.PublicTournamentSnapshotTournament>(),
			}, DateTime.UtcNow);
		}

		var payload = PublicTournamentSnapshotJson.Deserialize(row.SnapshotJson);

		return (payload ?? new Models.Domain.Tournament.PublicTournamentSnapshotPayload
		{
			GeneratedAtUtc = row.UpdatedAt,
			Tournaments = Array.Empty<Models.Domain.Tournament.PublicTournamentSnapshotTournament>(),
		}, row.UpdatedAt);
	}

	private Task<PublicTournamentSnapshot?> TryGetSnapshotRowAsync()
	{
		return this.dbContext.PublicTournamentSnapshots
			.AsNoTracking()
			.SingleOrDefaultAsync(s => s.Key == RefreshPublicTournamentSnapshotCommand.SnapshotKey, this.HttpContext.RequestAborted);
	}

	private void ApplyCacheHeaders(DateTime updatedAt, string? scope = null)
	{
		var suffix = string.IsNullOrWhiteSpace(scope)
			? ""
			: $"-{scope.ToLowerInvariant()}";

		this.Response.Headers.CacheControl = "public,max-age=300,s-maxage=86400,stale-while-revalidate=600";
		this.Response.Headers.ETag = $"W/\"public-tournaments{suffix}-{updatedAt.ToFileTimeUtc()}\"";
		this.Response.Headers.LastModified = updatedAt.ToUniversalTime().ToString("R");
	}
}
