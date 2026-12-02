import React from "react";
import { fireEvent, render, screen, waitFor } from "../../../utils/test-utils";
import EditPracticeModal from "./EditPracticeModal";

const mockUpdate = jest.fn();
jest.mock("../../../store/teamPracticesApi", () => ({
  useUpdatePracticeMutation: () => [mockUpdate, { isLoading: false }],
}));

const practice = {
  id: "PR_1", teamId: "TM_1", teamName: "Team A", name: "Training",
  description: "Drills", location: "Field",
  startsAt: "2027-03-21T09:00:00Z", endsAt: "2027-03-21T10:30:00Z",
  timeZone: "Europe/Madrid", isGuest: false, isManager: true, remindByEmail: false, remindInApp: false,
};

beforeEach(() => mockUpdate.mockReset());

test("edits the selected and later practices using the local time", async () => {
  const onClose = jest.fn();
  mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<EditPracticeModal practice={practice} onClose={onClose} />);

  expect(screen.getByLabelText("Date")).toHaveValue("2027-03-21");
  expect(screen.getByLabelText("Start time")).toHaveValue("10:00:00");
  fireEvent.change(screen.getByLabelText("Start time"), { target: { value: "11:15" } });
  fireEvent.change(screen.getByLabelText("Practice name"), { target: { value: "Training revised" } });
  fireEvent.change(screen.getByLabelText("Location"), { target: { value: "" } });
  fireEvent.click(screen.getByLabelText("Apply to this and later practices in the series"));
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));
  await waitFor(() => expect(onClose).toHaveBeenCalled());
  expect(mockUpdate).toHaveBeenCalledWith({
    teamId: "TM_1",
    practiceId: "PR_1",
    updateTeamPracticeRequest: {
      name: "Training revised", description: "Drills", location: null, date: "2027-03-21",
      time: "11:15:00", durationMinutes: 90, timeZone: "Europe/Madrid", includeFuture: true,
    },
  });
});

test("keeps the form open when saving fails", async () => {
  const onClose = jest.fn();
  mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(new Error("failed")) });
  render(<EditPracticeModal practice={practice} onClose={onClose} />);
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not update the practice");
  expect(onClose).not.toHaveBeenCalled();
});
