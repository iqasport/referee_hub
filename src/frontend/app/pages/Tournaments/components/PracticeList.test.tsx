import React from "react";
import { fireEvent, render, screen, waitFor, within } from "../../../utils/test-utils";
import PracticeList from "./PracticeList";

const mockRespond = jest.fn();
const mockInvite = jest.fn();
const mockAttendance = jest.fn();
const mockCancel = jest.fn();
jest.mock("./PracticeInviteLink", () => function MockPracticeInviteLink() {
  return <div>Invite with a link</div>;
});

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
  goingCount: 2,
  maybeCount: 1,
  notGoingCount: 1,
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
  expect(screen.queryByRole("button", { name: "Attendance details" })).not.toBeInTheDocument();
  expect(screen.getByText("2 going")).toBeInTheDocument();
  expect(screen.getByText("1 maybe")).toBeInTheDocument();
  expect(screen.getByText("1 not going")).toBeInTheDocument();
  expect(mockAttendance).not.toHaveBeenCalled();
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

test.each([true, false])("shows counts and lazily loads grouped names for a team participant (manager: %s)", (isManager) => {
  mockAttendance.mockReturnValue({
    currentData: [
      { userId: "U_1", firstName: "Alex", lastName: "Smith", isGuest: false, response: "Yes" },
      { userId: "U_2", firstName: "Sam", lastName: "Lee", isGuest: true, response: "Maybe" },
      { userId: "U_3", firstName: "Jo", lastName: "Doe", isGuest: false, response: "No" },
      { userId: "U_4", firstName: "Pat", lastName: "Jones", isGuest: false },
    ],
    isFetching: false, isError: false,
  });
  render(<PracticeList practices={[{ ...practice, isManager }]} cacheScope="user-a" />);
  expect(mockAttendance).not.toHaveBeenCalled();

  expect(screen.getByText("2 going")).toBeInTheDocument();
  const details = screen.getByRole("button", { name: "Attendance details" });
  expect(details).toHaveAttribute("aria-expanded", "false");
  fireEvent.click(details);
  expect(details).toHaveAttribute("aria-expanded", "true");
  expect(mockAttendance).toHaveBeenCalledWith(
    { teamId: "TM_1", practiceId: "PR_1", cacheScope: "user-a" }, { refetchOnMountOrArgChange: true }
  );
  expect(within(screen.getByRole("list", { name: "Yes for Training" })).getByText("Alex Smith")).toBeInTheDocument();
  expect(within(screen.getByRole("list", { name: "Maybe for Training" })).getByText("Guest")).toBeInTheDocument();
  expect(within(screen.getByRole("list", { name: "No for Training" })).getByText("Jo Doe")).toBeInTheDocument();
  expect(within(screen.getByRole("list", { name: "Not answered for Training" })).getByText("Pat Jones")).toBeInTheDocument();
  expect(screen.getAllByRole("heading", { level: 4 }).map((heading) => heading.textContent)).toEqual([
    "Who is attending?", "Yes (1)", "Maybe (1)", "No (1)", "Not answered (1)",
  ]);
  fireEvent.click(screen.getByRole("button", { name: "Hide attendance details" }));
  expect(screen.queryByText("Alex Smith")).not.toBeInTheDocument();
});

test.each(["Yes", "No", "Maybe", undefined] as const)("marks the chosen %s response without redundant answer text", (response) => {
  render(<PracticeList practices={[{ ...practice, response }]} cacheScope="user-a" />);
  const group = within(screen.getByRole("group", { name: "Response to Training" }));
  expect(group.getByText("Going?")).toBeInTheDocument();
  expect(group.queryByText("Not answered")).not.toBeInTheDocument();
  for (const label of ["Yes", "No", "Maybe"]) {
    expect(group.getByText(label)).toBe(group.getByRole("button", { name: label }));
  }
  const buttons = group.getAllByRole("button");
  for (const button of buttons) {
    expect(button).toHaveAttribute("data-response", button.textContent);
    expect(button).toHaveAttribute("aria-pressed", String(button.textContent === response));
  }
});

test.each([
  [{ isFetching: true, isError: false }, "Loading attendance..."],
  [{ isFetching: false, isError: true }, "Could not load attendance."],
])("surfaces attendance query state %j", (state, message) => {
  mockAttendance.mockReturnValue(state);
  render(<PracticeList practices={[practice]} cacheScope="user-a" />);
  fireEvent.click(screen.getByRole("button", { name: "Attendance details" }));
  expect(screen.getByText(message)).toBeInTheDocument();
  expect(screen.queryByText("No participants yet.")).not.toBeInTheDocument();
});

test("shows one empty attendance message without response groups, and updates card counts", () => {
  mockAttendance.mockReturnValue({ currentData: [], isFetching: false, isError: false });
  const { rerender } = render(<PracticeList practices={[{ ...practice, goingCount: 0, maybeCount: 0, notGoingCount: 0 }]} cacheScope="user-a" />);
  expect(screen.queryByLabelText("Attendance summary for Training")).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Attendance details" }));
  expect(screen.getByText("No participants yet.")).toBeInTheDocument();
  expect(screen.queryByRole("list")).not.toBeInTheDocument();
  expect(screen.getByRole("heading", { level: 4 })).toHaveTextContent("Who is attending?");
  rerender(<PracticeList practices={[practice]} cacheScope="user-a" />);
  expect(screen.getByText("2 going")).toBeInTheDocument();
  expect(screen.queryByText("0 going")).not.toBeInTheDocument();
});

test.each([
  [{ goingCount: 1, maybeCount: 0, notGoingCount: 0 }, "1 going"],
  [{ goingCount: 0, maybeCount: 2, notGoingCount: 0 }, "2 maybe"],
  [{ goingCount: 0, maybeCount: 0, notGoingCount: 3 }, "3 not going"],
])("shows only nonzero attendance badges for %j", (counts, text) => {
  render(<PracticeList practices={[{ ...practice, ...counts }]} cacheScope="user-a" />);
  expect(screen.getByLabelText("Attendance summary for Training")).toHaveTextContent(text);
  expect(screen.queryByText("0 going")).not.toBeInTheDocument();
  expect(screen.queryByText("0 maybe")).not.toBeInTheDocument();
  expect(screen.queryByText("0 not going")).not.toBeInTheDocument();
});

test("hides empty response groups and removes groups when their last participant changes response", () => {
  mockAttendance.mockReturnValue({
    currentData: [
      { userId: "U_1", firstName: "Alex", response: "Yes" },
      { userId: "U_2", firstName: "Sam", response: "Yes" },
      { userId: "U_3", firstName: "Pat", response: null },
    ],
    isFetching: false, isError: false,
  });
  render(<PracticeList practices={[practice]} cacheScope="user-a" />);
  fireEvent.click(screen.getByRole("button", { name: "Attendance details" }));
  expect(screen.getAllByRole("heading", { level: 4 }).map((heading) => heading.textContent)).toEqual([
    "Who is attending?", "Yes (2)", "Not answered (1)",
  ]);
  mockAttendance.mockReturnValue({
    currentData: [
      { userId: "U_1", firstName: "Alex", response: "No" },
      { userId: "U_2", firstName: "Sam", response: "No" },
      { userId: "U_3", firstName: "Pat", response: "No" },
    ],
    isFetching: false, isError: false,
  });
  fireEvent.click(screen.getByRole("button", { name: "Hide attendance details" }));
  fireEvent.click(screen.getByRole("button", { name: "Attendance details" }));
  expect(screen.getAllByRole("heading", { level: 4 }).map((heading) => heading.textContent)).toEqual([
    "Who is attending?", "No (3)",
  ]);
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
