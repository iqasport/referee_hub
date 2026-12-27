import Papa from "papaparse";
import { TournamentInviteViewModel, TournamentParticipantViewModel } from "../../../store/serviceApi";
import { isRefereeInvite } from "./inviteUtils";

type VolunteerObservation = {
  positions?: string[];
  excitement?: number | "";
  experience?: number | "";
  affiliatedTeamId?: string;
  associatedTeamIds?: string[];
};

export function createVolunteerCsv(
  invites: TournamentInviteViewModel[],
  teams: TournamentParticipantViewModel[]
): string {
  const teamNames = new Map(teams.filter((team) => team.teamId).map((team) => [team.teamId, team.teamName]));
  const teamName = (id: string) => teamNames.get(id) || id;
  const rows = invites.filter((invite) => isRefereeInvite(invite) && invite.status === "approved").map((invite) => {
    let observation: VolunteerObservation = {};
    if (invite.observations) {
      try {
        const parsed: unknown = JSON.parse(invite.observations);
        if (parsed && typeof parsed === "object" && !Array.isArray(parsed)) {
          observation = parsed as VolunteerObservation;
        }
      } catch {
        // The raw observations remain available in the CSV.
      }
    }

    return [
      invite.participantName || "",
      invite.participantId || "",
      Array.isArray(observation.positions) ? observation.positions.join(", ") : "",
      observation.excitement ?? "",
      observation.experience ?? "",
      observation.affiliatedTeamId ? teamName(observation.affiliatedTeamId) : "",
      Array.isArray(observation.associatedTeamIds) ? observation.associatedTeamIds.map(teamName).join(", ") : "",
      invite.observations || "",
      invite.createdAt || "",
      invite.status || "",
      invite.initiatorUserId || "",
      invite.tournamentManagerApproval?.status || "",
      invite.tournamentManagerApproval?.date || "",
      invite.participantApproval?.status || "",
      invite.participantApproval?.date || "",
    ];
  });

  return Papa.unparse({
    fields: [
      "Name", "Participant ID", "Positions", "Excitement", "Experience",
      "Affiliated Team", "Associated Teams", "Raw Observations", "Submitted At",
      "Status", "Initiator User ID", "Manager Approval", "Manager Approval Date",
      "Participant Approval", "Participant Approval Date",
    ],
    data: rows,
  }, { escapeFormulae: /^[\s]*[=+\-@\t\r]/ });
}
