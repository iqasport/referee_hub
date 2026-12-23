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
  goingCount: 0, maybeCount: 0, notGoingCount: 0,
};

beforeEach(() => mockUpdate.mockReset());

test("edits the selected and later practices using the local time", async () => {
  const onClose = jest.fn();
  mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<EditPracticeModal practice={practice} onClose={onClose} />);

  expect(screen.getByLabelText("Date")).toHaveValue("2027-03-21");
  expect(screen.getByLabelText("Start time")).toHaveValue("10:00");
  fireEvent.change(screen.getByLabelText("Start time"), { target: { value: "11:15" } });
  fireEvent.change(screen.getByLabelText("Practice name"), { target: { value: "Training revised" } });
  fireEvent.change(screen.getByLabelText("Location (optional)"), { target: { value: "" } });
  fireEvent.click(screen.getByRole("radio", { name: "This and future practices" }));
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));
  await waitFor(() => expect(onClose).toHaveBeenCalled());
  expect(mockUpdate).toHaveBeenCalledWith({
    teamId: "TM_1",
    practiceId: "PR_1",
    updateTeamPracticeRequest: {
      name: "Training revised", description: "Drills", location: null, date: "2027-03-21",
      time: "11:15:00", durationMinutes: 90, timeZone: "Europe/Madrid", includeFuture: true, includeAll: false,
    },
  });
});

test.each([
  ["Only this practice", false],
  ["All practices in this series", true],
])("saves the %s scope", async (label, includeAll) => {
  const onClose = jest.fn();
  mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<EditPracticeModal practice={practice} onClose={onClose} />);
  expect(screen.getByRole("group", { name: "Practice details" })).toBeInTheDocument();
  expect(screen.getByRole("group", { name: "Date & time" })).toBeInTheDocument();
  expect(screen.getByRole("radio", { name: "Only this practice" })).toBeChecked();
  fireEvent.click(screen.getByRole("radio", { name: label }));
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));
  await waitFor(() => expect(onClose).toHaveBeenCalled());
  expect(mockUpdate).toHaveBeenCalledWith({
    teamId: "TM_1", practiceId: "PR_1",
    updateTeamPracticeRequest: {
      name: "Training", description: "Drills", location: "Field", date: "2027-03-21",
      time: "10:00:00", durationMinutes: 90, timeZone: "Europe/Madrid", includeFuture: false, includeAll,
    },
  });
});

test("preserves nonzero seconds while displaying ordinary times without seconds", async () => {
  mockUpdate.mockReturnValue({ unwrap: () => Promise.resolve() });
  render(<EditPracticeModal practice={{ ...practice, startsAt: "2027-03-21T09:00:30Z", endsAt: "2027-03-21T10:30:30Z" }} onClose={jest.fn()} />);
  expect(screen.getByLabelText("Start time")).toHaveValue("10:00:30");
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));
  await waitFor(() => expect(mockUpdate).toHaveBeenCalled());
  expect(mockUpdate.mock.calls[0][0].updateTeamPracticeRequest.time).toBe("10:00:30");
});

test("keeps the form open when saving fails", async () => {
  const onClose = jest.fn();
  mockUpdate.mockReturnValue({ unwrap: () => Promise.reject(new Error("failed")) });
  render(<EditPracticeModal practice={practice} onClose={onClose} />);
  fireEvent.click(screen.getByRole("button", { name: "Save changes" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not update the practice");
  expect(onClose).not.toHaveBeenCalled();
});
