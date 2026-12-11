import React from "react";
import { fireEvent, render, screen } from "../../utils/test-utils";
import Tournament from "./Tournaments";

const mockUser = jest.fn();
const mockTournaments = jest.fn();
const mockPractices = jest.fn();
const mockManagedTeams = jest.fn();

jest.mock("../../CurrentUserContext", () => ({ useCurrentUser: () => mockUser() }));
jest.mock("./hooks/useTournamentsData", () => ({ useTournamentsData: () => mockTournaments() }));
jest.mock("../../store/teamPracticesApi", () => ({
  useGetPracticesQuery: (...args: unknown[]) => mockPractices(...args),
  useUpdatePracticeResponseMutation: () => [jest.fn(), { isLoading: false }],
  useInvitePracticeGuestMutation: () => [jest.fn(), { isLoading: false }],
  useCancelPracticeMutation: () => [jest.fn(), { isLoading: false }],
}));
jest.mock("../../store/serviceApi", () => ({
  ...jest.requireActual("../../store/serviceApi"),
  useGetManagedTeamsQuery: (...args: unknown[]) => mockManagedTeams(...args),
}));
jest.mock("./components/AddPracticeModal", () => () => null);
jest.mock("./components/AddTournamentModal", () => () => null);

const practice = {
  id: "PR_1",
  teamId: "TM_1",
  teamName: "Team A",
  name: "Training",
  startsAt: "2027-01-01T00:30:00Z",
  endsAt: "2027-01-01T02:00:00Z",
  timeZone: "America/Los_Angeles",
  isGuest: true,
  isManager: false,
  remindByEmail: false,
  remindInApp: false,
  goingCount: 0,
  maybeCount: 0,
  notGoingCount: 0,
};

describe("Events practices", () => {
  beforeEach(() => {
    jest.useFakeTimers().setSystemTime(new Date("2026-12-01T12:00:00Z"));
    mockUser.mockReturnValue({ currentUser: { userId: "U_1" }, isLoading: false, isError: false });
    mockTournaments.mockReturnValue({
      isAnonymous: false, isLoading: false, isError: false,
      allTournaments: [], paginatedTournaments: [], publicTournamentsFromApi: [],
    });
    mockPractices.mockReturnValue({ currentData: [practice], isLoading: false, isError: false });
    mockManagedTeams.mockReturnValue({ currentData: [], isError: false });
  });

  afterEach(() => jest.useRealTimers());

  test("shows labeled guest practices and their time zone in list and calendar", () => {
    render(<Tournament />);
    expect(screen.getByText("Practice · Guest")).toBeInTheDocument();
    expect(screen.getByText("16:30 – 18:00")).toBeInTheDocument();
    expect(screen.getByText("America/Los_Angeles")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Calendar view" }));
    expect(screen.getByText("Practice: Training")).toHaveClass("tc-practice-chip");
    fireEvent.click(screen.getByRole("button", { name: "December 31: 1 event(s)" }));
    expect(screen.getByText(/16:30 \(America\/Los_Angeles\) · Team A · Guest/)).toBeInTheDocument();
  });

  test("never displays cached practices to anonymous visitors", () => {
    mockTournaments.mockReturnValue({
      isAnonymous: true, isLoading: false, isError: false,
      allTournaments: [], paginatedTournaments: [], publicTournamentsFromApi: [],
    });
    render(<Tournament />);

    expect(mockPractices).toHaveBeenLastCalledWith(
      { cacheScope: JSON.stringify(["U_1", ""]) },
      { skip: true, refetchOnMountOrArgChange: true }
    );
    expect(screen.queryByText("Training")).not.toBeInTheDocument();
  });

  test("keeps every practice in the calendar when the list is paged", () => {
    mockPractices.mockReturnValue({
      currentData: Array.from({ length: 6 }, (_, index) => ({ ...practice, id: `PR_${index}`, name: `Training ${index}` })),
      isError: false,
    });
    render(<Tournament />);
    expect(screen.getAllByRole("article")).toHaveLength(5);
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    expect(screen.getByRole("article")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Calendar view" }));
    expect(screen.getByRole("button", { name: "December 31: 6 event(s)" })).toBeInTheDocument();
  });

  test("places practices after the tournament list", () => {
    render(<Tournament />);
    const tournaments = screen.getByText("No tournaments available.");
    const practices = screen.getByRole("region", { name: "Practices" });
    expect(tournaments.compareDocumentPosition(practices) & Node.DOCUMENT_POSITION_FOLLOWING).not.toBe(0);
  });
});
