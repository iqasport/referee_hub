import React from "react";
import { fireEvent, render, screen } from "../../../utils/test-utils";
import PracticeInviteLink from "./PracticeInviteLink";

const mockCreate = jest.fn();
jest.mock("../../../store/teamPracticesApi", () => ({
  useCreatePracticeInvitationLinkMutation: () => [mockCreate, { isLoading: false }],
}));

test("creates a link to only the selected practice and surfaces clipboard failures", async () => {
  mockCreate.mockReturnValue({ unwrap: () => Promise.resolve({ token: "protected-token", expiresAt: "2027-01-01T10:00:00Z" }) });
  render(<PracticeInviteLink practice={{
    id: "PR_1", teamId: "TM_1", teamName: "Team A", name: "Training",
    startsAt: "2027-01-01T10:00:00Z", endsAt: "2027-01-01T11:00:00Z", timeZone: "UTC",
    isGuest: false, isManager: true, remindByEmail: false, remindInApp: false,
    goingCount: 0, maybeCount: 0, notGoingCount: 0,
  }} />);
  fireEvent.click(screen.getByRole("button", { name: "Create invitation link" }));
  expect(await screen.findByLabelText("Invitation link")).toHaveValue(`${window.location.origin}/practice-invitation#protected-token`);
  expect(mockCreate).toHaveBeenCalledWith({ teamId: "TM_1", practiceId: "PR_1" });
  fireEvent.click(screen.getByRole("button", { name: "Copy invitation link" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("copy it manually");
});
