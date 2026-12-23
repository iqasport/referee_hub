import React from "react";
import { fireEvent, render, screen } from "../../../utils/test-utils";
import PracticeReminderForm from "./PracticeReminderForm";

const mockUpdate = jest.fn();
jest.mock("../../../store/teamPracticesApi", () => ({
  useUpdatePracticeReminderMutation: () => [mockUpdate, { isLoading: false }],
}));

const practice = {
  id: "PR_1", teamId: "TM_1", teamName: "Team A", name: "Training",
  startsAt: "2027-03-21T09:00:00Z", endsAt: "2027-03-21T10:30:00Z",
  timeZone: "Europe/Madrid", isGuest: false, isManager: false, remindByEmail: false, remindInApp: false,
  goingCount: 0, maybeCount: 0, notGoingCount: 0,
};

beforeEach(() => mockUpdate.mockReset());

test("requires a delivery channel and saves the selected reminder", async () => {
  mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<PracticeReminderForm practice={practice} />);
  fireEvent.change(screen.getByLabelText("Remind me"), { target: { value: "1440" } });
  fireEvent.click(screen.getByRole("button", { name: "Save reminder" }));
  expect(screen.getByRole("alert")).toHaveTextContent("Choose at least one");
  expect(mockUpdate).not.toHaveBeenCalled();
  fireEvent.click(screen.getByLabelText("In app"));
  fireEvent.click(screen.getByLabelText("Email"));
  fireEvent.click(screen.getByRole("button", { name: "Save reminder" }));
  expect(mockUpdate).toHaveBeenCalledWith({
    practiceId: "PR_1",
    updatePracticeReminderRequest: { reminderMinutes: 1440, remindByEmail: true, remindInApp: true },
  });
  expect(await screen.findByRole("status")).toHaveTextContent("Reminder saved");
});

test("disables an existing reminder and reports failures", async () => {
  mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(new Error("failed")) });
  render(<PracticeReminderForm practice={{ ...practice, reminderMinutes: 60, remindInApp: true }} />);
  fireEvent.change(screen.getByLabelText("Remind me"), { target: { value: "" } });
  fireEvent.click(screen.getByRole("button", { name: "Save reminder" }));
  expect(mockUpdate).toHaveBeenCalledWith({
    practiceId: "PR_1",
    updatePracticeReminderRequest: { reminderMinutes: null, remindByEmail: false, remindInApp: false },
  });
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not save your reminder");
});
