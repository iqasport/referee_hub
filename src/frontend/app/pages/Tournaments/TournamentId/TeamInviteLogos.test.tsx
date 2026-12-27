import { act, fireEvent, render, screen } from "@testing-library/react";
import React, { createRef } from "react";
import { useGetTournamentInvitesQuery } from "../../../store/serviceApi";
import InviteTeamsModal, { InviteTeamsModalRef } from "./InviteTeamsModal";
import TeamRegistrationsModal, { TeamRegistrationsModalRef } from "./TeamRegistrationsModal";

jest.mock("../../../store/serviceApi", () => ({
  useGetTournamentInvitesQuery: jest.fn(),
  useRespondToInviteMutation: () => [jest.fn()],
  useGetNgbsQuery: () => ({ data: { items: [] } }),
  useGetEligibleNgbsQuery: () => ({}),
  useGetNgbTeamsQuery: () => ({}),
  useGetParticipantsQuery: () => ({}),
  useCreateInviteMutation: () => [jest.fn()],
}));
jest.mock("./RosterViewModal", () => {
  const ReactActual = jest.requireActual("react");
  return { __esModule: true, default: ReactActual.forwardRef(() => null) };
});

const invites = [
  { participantType: "team", participantId: "TM_1", participantName: "Team One", logoUri: "logo.png", status: "pending", createdAt: "2026-01-01" },
  { participantType: "referee", participantId: "U_1", participantName: "Volunteer", status: "pending", createdAt: "2026-01-01" },
];

describe("team invite logos", () => {
  beforeEach(() => {
    (useGetTournamentInvitesQuery as jest.Mock).mockReturnValue({ data: invites, refetch: jest.fn() });
  });

  it("shows team logos in the registrations list and details", () => {
    const ref = createRef<TeamRegistrationsModalRef>();
    render(<TeamRegistrationsModal ref={ref} />);
    act(() => ref.current?.open("TR_1", "Cup"));
    expect(screen.getByRole("img", { name: "Team One logo" })).toHaveAttribute("src", "logo.png");
    expect(screen.queryByText("Volunteer")).not.toBeInTheDocument();
    fireEvent.click(screen.getByText("Team One"));
    expect(screen.getByRole("img", { name: "Team One logo" })).toBeInTheDocument();
  });

  it("shows only teams with their logos in sent invites", () => {
    const ref = createRef<InviteTeamsModalRef>();
    render(<InviteTeamsModal ref={ref} />);
    act(() => ref.current?.open({ id: "TR_1", name: "Cup" }));
    expect(screen.getByText("Sent Invites")).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Team One logo" })).toBeInTheDocument();
    expect(screen.queryByText("Volunteer")).not.toBeInTheDocument();
  });
});
