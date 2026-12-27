import { render, screen } from "@testing-library/react";
import React from "react";
import { useGetParticipantsQuery } from "../../../store/serviceApi";
import { useGetPublicTournamentParticipantsQuery } from "../../../store/publicTournamentParticipantsApi";
import ParticipantStats from "./ParticipantStats";

jest.mock("../../../store/serviceApi", () => ({
  useGetParticipantsQuery: jest.fn(),
}));
jest.mock("../../../store/publicTournamentParticipantsApi", () => ({
  useGetPublicTournamentParticipantsQuery: jest.fn(),
}));

const publicQuery = useGetPublicTournamentParticipantsQuery as jest.Mock;
const privateQuery = useGetParticipantsQuery as jest.Mock;

describe("ParticipantStats", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    publicQuery.mockReturnValue({});
    privateQuery.mockReturnValue({});
  });

  it("shows public counts and a stable random sample of at most eight logos", () => {
    const teams = Array.from({ length: 10 }, (_, index) => ({
      teamId: `TM_${index}`,
      teamName: `Team ${index}`,
      logoUri: `https://example.com/${index}.png`,
    }));
    publicQuery.mockReturnValue({ data: { teamCount: 10, playerCount: 30, teams } });
    const random = jest.spyOn(Math, "random").mockReturnValue(0);
    const { rerender } = render(<ParticipantStats tournamentId="TR_1" isPrivate={false} />);
    const names = screen.getAllByRole("img").map((image) => image.getAttribute("alt"));
    expect(names).toHaveLength(8);
    expect(names).toEqual(teams.slice(1, 9).map((team) => `${team.teamName} logo`));
    expect(screen.getByText("10")).toBeInTheDocument();
    expect(screen.getByText("30")).toBeInTheDocument();
    expect(screen.queryByText("Private Tournament")).not.toBeInTheDocument();
    expect(privateQuery).toHaveBeenCalledWith({ tournamentId: "TR_1" }, expect.objectContaining({ skip: true }));
    rerender(<ParticipantStats tournamentId="TR_1" isPrivate={false} />);
    expect(screen.getAllByRole("img").map((image) => image.getAttribute("alt"))).toEqual(names);
    random.mockRestore();
  });

  it("uses the authorized participant data for private tournaments", () => {
    privateQuery.mockReturnValue({
      data: [{ teamId: "TM_1", teamName: "Team One", logoUri: "logo.png", players: [{}, {}] }],
    });
    render(<ParticipantStats tournamentId="TR_1" isPrivate />);
    expect(publicQuery).toHaveBeenCalledWith({ tournamentId: "TR_1" }, expect.objectContaining({ skip: true }));
    expect(screen.getByText("1")).toBeInTheDocument();
    expect(screen.getByText("2")).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Team One logo" })).toBeInTheDocument();
  });

  it("shows an error instead of empty counts when loading fails", () => {
    publicQuery.mockReturnValue({ isError: true });
    render(<ParticipantStats tournamentId="TR_1" isPrivate={false} />);
    expect(screen.getByText("Failed to load participants.")).toBeInTheDocument();
  });
});
