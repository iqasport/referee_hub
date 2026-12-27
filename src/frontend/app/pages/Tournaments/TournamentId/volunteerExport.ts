import Papa from "papaparse";
import { ApprovalStatusViewModel, TournamentInviteViewModel, TournamentParticipantViewModel } from "../../../store/serviceApi";
import { isRefereeInvite } from "./inviteUtils";

type VolunteerObservation = {
  positions?: string[];
  excitement?: number | "";
  experience?: number | "";
  affiliatedTeamId?: string;
  associatedTeamIds?: string[];
};

function parseObservation(raw?: string | null): VolunteerObservation {
  if (!raw) return {};
  try {
    const parsed: unknown = JSON.parse(raw);
    return parsed && typeof parsed === "object" && !Array.isArray(parsed) ? parsed as VolunteerObservation : {};
  } catch {
    // The raw observations remain available in the CSV.
    return {};
  }
}

function volunteerDetails(observation: VolunteerObservation, teamName: (id: string) => string) {
  return [
    Array.isArray(observation.positions) ? observation.positions.join(", ") : "",
    observation.excitement ?? "",
    observation.experience ?? "",
    observation.affiliatedTeamId ? teamName(observation.affiliatedTeamId) : "",
    Array.isArray(observation.associatedTeamIds) ? observation.associatedTeamIds.map(teamName).join(", ") : "",
  ];
}

function approvalDetails(approval?: ApprovalStatusViewModel) {
  return [approval?.status || "", approval?.date || ""];
}

function volunteerRow(invite: TournamentInviteViewModel, teamName: (id: string) => string) {
  return [
    invite.participantName || "",
    invite.participantId || "",
    ...volunteerDetails(parseObservation(invite.observations), teamName),
    invite.observations || "",
    invite.createdAt || "",
    invite.status || "",
    invite.initiatorUserId || "",
    ...approvalDetails(invite.tournamentManagerApproval),
    ...approvalDetails(invite.participantApproval),
  ];
}

export function createVolunteerCsv(
  invites: TournamentInviteViewModel[],
  teams: TournamentParticipantViewModel[]
): string {
  const teamNames = new Map(teams.filter((team) => team.teamId).map((team) => [team.teamId, team.teamName]));
  const teamName = (id: string) => teamNames.get(id) || id;
  const rows = invites
    .filter((invite) => isRefereeInvite(invite) && invite.status === "approved")
    .map((invite) => volunteerRow(invite, teamName));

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
