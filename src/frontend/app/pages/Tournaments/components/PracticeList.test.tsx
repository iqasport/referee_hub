import React from "react";
import { fireEvent, render, screen, waitFor } from "../../../utils/test-utils";
import PracticeList from "./PracticeList";

const mockRespond = jest.fn();
const mockInvite = jest.fn();
const mockAttendance = jest.fn();
const mockCancel = jest.fn();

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

  fireEvent.click(screen.getByRole("button", { name: "Show attendance" }));
  expect(mockAttendance).toHaveBeenCalledWith(
    { teamId: "TM_1", practiceId: "PR_1", cacheScope: "user-a" }, { refetchOnMountOrArgChange: true }
  );
  expect(screen.getByText("Alex Smith: Yes")).toBeInTheDocument();
  expect(screen.getByText("Sam Lee · Guest: Maybe")).toBeInTheDocument();
});
