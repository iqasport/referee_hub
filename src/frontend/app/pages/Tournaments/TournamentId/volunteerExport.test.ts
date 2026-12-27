import Papa from "papaparse";
import { TournamentInviteViewModel } from "../../../store/serviceApi";
import { createVolunteerCsv } from "./volunteerExport";

describe("createVolunteerCsv", () => {
  it("exports only approved referees with all registration details and safe CSV escaping", () => {
    const invites: TournamentInviteViewModel[] = [
      {
        participantType: "referee",
        participantId: "U_1",
        participantName: 'Doe, "Jane"',
        status: "approved",
        observations: JSON.stringify({
          positions: ["Head Referee", "Flag Runner"],
          excitement: 0,
          experience: 3,
          affiliatedTeamId: "T_1",
          associatedTeamIds: ["T_1", "T_missing"],
        }),
        createdAt: "2026-01-01T10:00:00Z",
        initiatorUserId: "U_1",
        tournamentManagerApproval: { status: "approved", date: "2026-01-02T10:00:00Z" },
        participantApproval: { status: "approved", date: "2026-01-01T10:00:00Z" },
      },
      { participantType: "referee", participantName: "Pending", status: "pending" },
      { participantType: "referee", participantName: "Rejected", status: "rejected" },
      { participantType: "team", participantName: "Team", status: "approved" },
      { participantType: "referee", participantName: "=HYPERLINK(\"bad\")", status: "approved", observations: "not JSON" },
    ];

    const csv = createVolunteerCsv(invites, [{ teamId: "T_1", teamName: "Team, One" }]);
    const parsed = Papa.parse<Record<string, string>>(csv, { header: true });

    expect(parsed.errors).toEqual([]);
    expect(parsed.data).toHaveLength(2);
    expect(parsed.data[0]).toEqual({
      "Name": 'Doe, "Jane"',
      "Participant ID": "U_1",
      "Positions": "Head Referee, Flag Runner",
      "Excitement": "0",
      "Experience": "3",
      "Affiliated Team": "Team, One",
      "Associated Teams": "Team, One, T_missing",
      "Raw Observations": invites[0].observations,
      "Submitted At": "2026-01-01T10:00:00Z",
      "Status": "approved",
      "Initiator User ID": "U_1",
      "Manager Approval": "approved",
      "Manager Approval Date": "2026-01-02T10:00:00Z",
      "Participant Approval": "approved",
      "Participant Approval Date": "2026-01-01T10:00:00Z",
    });
    expect(parsed.data[1]["Name"]).toBe("'=HYPERLINK(\"bad\")");
    expect(parsed.data[1]["Raw Observations"]).toBe("not JSON");
    expect(parsed.data[1]["Positions"]).toBe("");
  });
});
