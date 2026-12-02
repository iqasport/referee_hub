import React from "react";
import { fireEvent, render, screen, waitFor } from "../../../utils/test-utils";
import PracticeList from "./PracticeList";

const mockRespond = jest.fn();
const mockInvite = jest.fn();
const mockAttendance = jest.fn();
const mockCancel = jest.fn();
jest.mock("./PracticeInviteLink", () => () => <div>Invite with a link</div>);

jest.mock("../../../store/teamPracticesApi", () => ({
  useUpdatePracticeResponseMutation: () => [mockRespond, { isLoading: false }],
  useInvitePracticeGuestMutation: () => [mockInvite, { isLoading: false }],
  useGetPracticeAttendanceQuery: (...args: unknown[]) => mockAttendance(...args),
  useCancelPracticeMutation: () => [mockCancel, { isLoading: false }],
}));

const practice = {
  id: "PR_1",
  teamId: "TM_1",
  teamName: "Team A",
  name: "Training",
  startsAt: "2027-01-01T10:00:00Z",
  endsAt: "2027-01-01T11:00:00Z",
  timeZone: "Europe/Madrid",
  isGuest: false,
  isManager: true,
  remindByEmail: false,
  remindInApp: false,
};

beforeEach(() => {
  mockRespond.mockReset();
  mockInvite.mockReset();
  mockAttendance.mockReset();
  mockCancel.mockReset();
});

test("saves a response and invites a guest to the selected occurrence", async () => {
  mockRespond.mockReturnValue({ unwrap: () => Promise.resolve() });
  mockInvite.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<PracticeList practices={[practice]} cacheScope="user-a" />);

  fireEvent.click(screen.getByRole("button", { name: "Maybe" }));
  expect(mockRespond).toHaveBeenCalledWith({
    practiceId: "PR_1", updatePracticeResponseRequest: { response: "Maybe" },
  });
  fireEvent.click(screen.getByRole("button", { name: "Manage practice" }));
  fireEvent.change(screen.getByLabelText("Invite a guest by email"), { target: { value: "guest@example.com" } });
  fireEvent.click(screen.getByRole("button", { name: "Add guest" }));
  expect(mockInvite).toHaveBeenCalledWith({
    teamId: "TM_1", practiceId: "PR_1", invitePracticeGuestRequest: { email: "guest@example.com" },
  });
  expect(await screen.findByRole("status")).toHaveTextContent("Guest added to this practice.");
});

test("reports failures and hides invitations from non-managers", async () => {
  mockRespond.mockReturnValue({ unwrap: () => Promise.reject(new Error("failed")) });
  render(<PracticeList practices={[{ ...practice, isManager: false, isGuest: true }]} cacheScope="user-a" />);

  expect(screen.queryByLabelText("Invite a guest by email")).not.toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Show attendance" })).not.toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Cancel this practice" })).not.toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Edit practice" })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "No" }));
  await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent("Could not save your response"));
});

test("asks for confirmation before cancelling the selected and later occurrences", async () => {
  const confirm = jest.spyOn(window, "confirm").mockReturnValueOnce(false).mockReturnValueOnce(true);
  mockCancel.mockReturnValue({ unwrap: () => Promise.reject(new Error("failed")) });
  render(<PracticeList practices={[practice]} cacheScope="user-a" />);

  fireEvent.click(screen.getByRole("button", { name: "Manage practice" }));
  fireEvent.click(screen.getByRole("button", { name: "Cancel this practice" }));
  expect(mockCancel).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Cancel this and later practices" }));
  expect(mockCancel).toHaveBeenCalledWith({ teamId: "TM_1", practiceId: "PR_1", includeFuture: true });
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not cancel practice");
  confirm.mockRestore();
});

test("shows current attendee responses only when the manager opens attendance", () => {
  mockAttendance.mockReturnValue({
    currentData: [
      { userId: "U_1", firstName: "Alex", lastName: "Smith", isGuest: false, response: "Yes" },
      { userId: "U_2", firstName: "Sam", lastName: "Lee", isGuest: true, response: "Maybe" },
    ],
    isFetching: false, isError: false,
  });
  render(<PracticeList practices={[practice]} cacheScope="user-a" />);
  expect(mockAttendance).not.toHaveBeenCalled();

  expect(screen.queryByRole("button", { name: "Show attendance" })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Manage practice" }));
  fireEvent.click(screen.getByRole("button", { name: "Show attendance" }));
  expect(mockAttendance).toHaveBeenCalledWith(
    { teamId: "TM_1", practiceId: "PR_1", cacheScope: "user-a" }, { refetchOnMountOrArgChange: true }
  );
  expect(screen.getByText("Alex Smith: Yes")).toBeInTheDocument();
  expect(screen.getByText("Sam Lee · Guest: Maybe")).toBeInTheDocument();
});

test("limits a 52-occurrence series to five cards per page and keeps occurrence actions correct", () => {
  mockRespond.mockReturnValue({ unwrap: () => Promise.resolve() });
  const practices = Array.from({ length: 52 }, (_, index) => ({
    ...practice, id: `PR_${index + 1}`, name: `Training ${index + 1}`,
  }));
  render(<PracticeList practices={practices} cacheScope="user-a" />);
  expect(screen.getAllByRole("article")).toHaveLength(5);
  expect(screen.getByRole("heading", { name: "Training 1" })).toBeInTheDocument();
  expect(screen.queryByRole("heading", { name: "Training 6" })).not.toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Previous" })).toBeDisabled();
  fireEvent.click(screen.getByRole("button", { name: "Next" }));
  expect(screen.getByRole("heading", { name: "Training 6" })).toBeInTheDocument();
  fireEvent.click(screen.getAllByRole("button", { name: "Yes" })[0]);
  expect(mockRespond).toHaveBeenCalledWith({
    practiceId: "PR_6", updatePracticeResponseRequest: { response: "Yes" },
  });
  for (let page = 2; page < 11; page++) fireEvent.click(screen.getByRole("button", { name: "Next" }));
  expect(screen.getAllByRole("article")).toHaveLength(2);
  expect(screen.getByRole("status")).toHaveTextContent("Showing 51–52 of 52 practices");
  expect(screen.getByRole("button", { name: "Next" })).toBeDisabled();
});

test("clamps the page when practices are removed", () => {
  const practices = Array.from({ length: 6 }, (_, index) => ({ ...practice, id: `PR_${index}`, name: `Training ${index}` }));
  const { rerender } = render(<PracticeList practices={practices} cacheScope="user-a" />);
  fireEvent.click(screen.getByRole("button", { name: "Next" }));
  rerender(<PracticeList practices={practices.slice(0, 5)} cacheScope="user-a" />);
  expect(screen.getAllByRole("article")).toHaveLength(5);
  expect(screen.getByRole("heading", { name: "Training 0" })).toBeInTheDocument();
});
