import React from "react";
import { fireEvent, render, screen, waitFor } from "../../../utils/test-utils";
import AddPracticeModal from "./AddPracticeModal";

const mockCreate = jest.fn();
jest.mock("../../../store/teamPracticesApi", () => ({
  useCreatePracticesMutation: () => [mockCreate, { isLoading: false }],
}));

describe("AddPracticeModal", () => {
  beforeEach(() => mockCreate.mockReset());

  test("submits a weekly schedule with the selected time zone", async () => {
    const onClose = jest.fn();
    mockCreate.mockReturnValue({ unwrap: () => Promise.resolve(["PR_1"]) });
    render(<AddPracticeModal open onClose={onClose} teams={[{ teamId: "TM_1", teamName: "Team A" }]} />);

    fireEvent.change(screen.getByLabelText("Team"), { target: { value: "TM_1" } });
    fireEvent.change(screen.getByLabelText("Practice name"), { target: { value: "Training" } });
    fireEvent.change(screen.getByLabelText("Date"), { target: { value: "2027-03-21" } });
    fireEvent.change(screen.getByLabelText("Start time"), { target: { value: "10:00" } });
    fireEvent.change(screen.getByLabelText("Time zone (IANA)"), { target: { value: "Europe/Madrid" } });
    fireEvent.click(screen.getByLabelText("Repeat weekly"));
    fireEvent.change(screen.getByLabelText(/Repeat until/), { target: { value: "2027-04-04" } });
    fireEvent.click(screen.getByRole("button", { name: "Schedule" }));

    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(mockCreate).toHaveBeenCalledWith({
      teamId: "TM_1",
      createTeamPracticeRequest: {
        name: "Training",
        location: undefined,
        date: "2027-03-21",
        time: "10:00",
        durationMinutes: 90,
        timeZone: "Europe/Madrid",
        repeatUntil: "2027-04-04",
      },
    });
  });

  test("shows an error and stays open when scheduling fails", async () => {
    const onClose = jest.fn();
    mockCreate.mockReturnValue({ unwrap: () => Promise.reject(new Error("failure")) });
    render(<AddPracticeModal open onClose={onClose} teams={[{ teamId: "TM_1", teamName: "Team A" }]} />);
    fireEvent.change(screen.getByLabelText("Team"), { target: { value: "TM_1" } });
    fireEvent.change(screen.getByLabelText("Practice name"), { target: { value: "Training" } });
    fireEvent.change(screen.getByLabelText("Date"), { target: { value: "2027-03-21" } });
    fireEvent.change(screen.getByLabelText("Start time"), { target: { value: "10:00" } });
    fireEvent.click(screen.getByRole("button", { name: "Schedule" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Could not schedule");
    expect(onClose).not.toHaveBeenCalled();
  });
});
