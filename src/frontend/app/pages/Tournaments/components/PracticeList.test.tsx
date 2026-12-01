import React from "react";
import { fireEvent, render, screen, waitFor } from "../../../utils/test-utils";
import PracticeList from "./PracticeList";

const mockRespond = jest.fn();
const mockInvite = jest.fn();

jest.mock("../../../store/teamPracticesApi", () => ({
  useUpdatePracticeResponseMutation: () => [mockRespond, { isLoading: false }],
  useInvitePracticeGuestMutation: () => [mockInvite, { isLoading: false }],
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
};

beforeEach(() => {
  mockRespond.mockReset();
  mockInvite.mockReset();
});

test("saves a response and invites a guest to the selected occurrence", async () => {
  mockRespond.mockReturnValue({ unwrap: () => Promise.resolve() });
  mockInvite.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<PracticeList practices={[practice]} />);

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
  render(<PracticeList practices={[{ ...practice, isManager: false, isGuest: true }]} />);

  expect(screen.queryByLabelText("Invite a guest by email")).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "No" }));
  await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent("Could not save your response"));
});
