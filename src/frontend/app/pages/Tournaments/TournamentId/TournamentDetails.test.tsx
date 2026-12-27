import { render, screen } from "@testing-library/react";
import React from "react";

import { CurrentUserProvider } from "../../../CurrentUserContext";
import {
  useGetCurrentUserQuery,
  useGetManagedTeamsQuery,
  useGetPublicTournamentByIdQuery,
  useGetTournamentInvitesQuery,
} from "../../../store/serviceApi";
import { useGetPublicTournamentParticipantsQuery } from "../../../store/publicTournamentParticipantsApi";
import TournamentDetails from "./TournamentDetails";

jest.mock("../../../store/serviceApi", () => ({
  useGetTournamentQuery: () => ({
    data: {
      id: "TR_1",
      name: "Test Cup",
      startDate: "2099-01-01",
      endDate: "2099-01-02",
      isRegistrationOpen: true,
    },
    isLoading: false,
    isError: false,
  }),
  useGetTournamentManagersQuery: () => ({ data: [{ id: "U_1" }], isError: false }),
  useGetPublicTournamentByIdQuery: jest.fn(),
  useGetCurrentUserQuery: jest.fn(),
  useGetTournamentInvitesQuery: jest.fn(),
  useGetParticipantsQuery: () => ({ data: [], refetch: jest.fn() }),
  useGetManagedTeamsQuery: jest.fn(),
  useRespondToInviteMutation: () => [jest.fn()],
  useDeleteTournamentMutation: () => [jest.fn()],
}));
jest.mock("../../../store/publicTournamentParticipantsApi", () => ({
  useGetPublicTournamentParticipantsQuery: jest.fn(),
}));

jest.mock("../../../utils/navigationUtils", () => ({
  useNavigationParams: () => ({ tournamentId: "TR_1" }),
  useNavigate: () => jest.fn(),
}));

jest.mock("./components", () => ({
  TournamentHeader: () => null,
  TournamentInfoCards: () => null,
  TournamentAboutSection: () => null,
  RosterManager: () => null,
}));

function mockModal() {
  const ReactActual = jest.requireActual("react");
  return { __esModule: true, default: ReactActual.forwardRef(() => null) };
}
jest.mock("./RegisterTournamentModal", () => mockModal());
jest.mock("./ContactOrganizerModal", () => mockModal());
jest.mock("../components/AddTournamentModal", () => mockModal());
jest.mock("./TeamRegistrationsModal", () => mockModal());
jest.mock("./VolunteerRegistrationsModal", () => mockModal());
jest.mock("./VolunteerRegistrationModal", () => mockModal());
jest.mock("./InviteTeamsModal", () => mockModal());
jest.mock("./AddTournamentManagerModal", () => mockModal());

const mockUseGetCurrentUserQuery = useGetCurrentUserQuery as jest.Mock;
const mockUseGetManagedTeamsQuery = useGetManagedTeamsQuery as jest.Mock;
const mockUseGetTournamentInvitesQuery = useGetTournamentInvitesQuery as jest.Mock;
const mockPublicTournament = useGetPublicTournamentByIdQuery as jest.Mock;
const mockPublicParticipants = useGetPublicTournamentParticipantsQuery as jest.Mock;

const renderDetails = () =>
  render(
    <CurrentUserProvider>
      <TournamentDetails />
    </CurrentUserProvider>
  );

describe("TournamentDetails", () => {
  beforeEach(() => {
    const currentUser = { userId: "U_1", roles: [{ roleType: "TournamentManager", tournament: "TR_1" }] };
    mockUseGetCurrentUserQuery.mockReturnValue({
      data: currentUser,
      currentData: currentUser,
      isLoading: false,
      isError: false,
    });
    mockUseGetTournamentInvitesQuery.mockReturnValue({ data: [], refetch: jest.fn() });
    mockPublicTournament.mockReturnValue({
      data: { id: "TR_1", name: "Test Cup", startDate: "2099-01-01", endDate: "2099-01-02" },
      isLoading: false,
      isError: false,
    });
    mockPublicParticipants.mockReturnValue({ data: { teamCount: 0, playerCount: 0, teams: [] } });
  });

  it("lets a tournament manager who also manages teams register a team", () => {
    mockUseGetManagedTeamsQuery.mockReturnValue({ data: [{ teamId: "TM_1", teamName: "Yankees", ngb: "USA" }] });

    renderDetails();

    expect(screen.getByText("Manager Tools")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Register for Tournament" })).toBeInTheDocument();
    expect(screen.queryByText("Need Help?")).not.toBeInTheDocument();
  });

  it("hides team registration for a tournament manager without managed teams", () => {
    mockUseGetManagedTeamsQuery.mockReturnValue({ data: [] });

    renderDetails();

    expect(screen.getByText("Manager Tools")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Register for Tournament" })).not.toBeInTheDocument();
  });

  it("shows participant statistics to anonymous visitors", () => {
    mockUseGetCurrentUserQuery.mockReturnValue({ currentData: undefined, isLoading: false, isError: false });
    mockUseGetManagedTeamsQuery.mockReturnValue({ data: [] });
    mockPublicParticipants.mockReturnValue({
      data: { teamCount: 1, playerCount: 3, teams: [{ teamId: "TM_1", teamName: "Team One", logoUri: "logo.png" }] },
    });

    renderDetails();

    expect(screen.getByText("Teams Registered")).toBeInTheDocument();
    expect(screen.getByText("Players Registered")).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Team One logo" })).toBeInTheDocument();
    expect(screen.queryByText("Private Tournament")).not.toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 3 }).map(heading => heading.textContent).slice(-2))
      .toEqual(["Tournament Stats", "Need Help?"]);
  });

  it("keeps help below participant statistics for signed-in non-managers", () => {
    const currentUser = { userId: "U_2", roles: [] };
    mockUseGetCurrentUserQuery.mockReturnValue({
      data: currentUser,
      currentData: currentUser,
      isLoading: false,
      isError: false,
    });
    mockUseGetManagedTeamsQuery.mockReturnValue({ data: [] });

    renderDetails();

    expect(screen.getAllByRole("heading", { level: 3 }).map(heading => heading.textContent).slice(-2))
      .toEqual(["Tournament Stats", "Need Help?"]);
  });
});
