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
    fireEvent.change(screen.getByLabelText("Time zone"), { target: { value: "Europe/Madrid" } });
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
        time: "10:00:00",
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

  test("explains single and weekly scheduling without including a hidden repeat date", async () => {
    mockCreate.mockReturnValue({ unwrap: () => Promise.resolve(["PR_1"]) });
    render(<AddPracticeModal open onClose={jest.fn()} teams={[{ teamId: "TM_1", teamName: "Team A" }]} />);
    expect(screen.getByLabelText("Time zone")).toHaveAccessibleDescription(/All dates and times use this time zone/);
    expect(screen.queryByLabelText("Repeat until")).not.toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("Repeat weekly"));
    expect(screen.getByLabelText("Repeat weekly")).toHaveAccessibleDescription(/same local time/);
    fireEvent.change(screen.getByLabelText("Repeat until"), { target: { value: "2027-04-04" } });
    fireEvent.click(screen.getByLabelText("Repeat weekly"));
    expect(screen.queryByLabelText("Repeat until")).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Team"), { target: { value: "TM_1" } });
    fireEvent.change(screen.getByLabelText("Practice name"), { target: { value: "Training" } });
    fireEvent.change(screen.getByLabelText("Date"), { target: { value: "2027-03-21" } });
    fireEvent.change(screen.getByLabelText("Start time"), { target: { value: "10:00" } });
    fireEvent.click(screen.getByRole("button", { name: "Schedule" }));
    await waitFor(() => expect(mockCreate).toHaveBeenCalled());
    expect(mockCreate.mock.calls[0][0].createTeamPracticeRequest.repeatUntil).toBeUndefined();
  });

  test.each(["00:00", "14:30", "23:59"])("accepts 24-hour time %s", (time) => {
    render(<AddPracticeModal open onClose={jest.fn()} teams={[]} />);
    const input = screen.getByLabelText("Start time");
    fireEvent.change(input, { target: { value: time } });
    expect(input).toBeValid();
  });

  test.each(["24:00", "14:60", "2:30 PM"])("rejects invalid or 12-hour time %s", (time) => {
    render(<AddPracticeModal open onClose={jest.fn()} teams={[]} />);
    const input = screen.getByLabelText("Start time");
    fireEvent.change(input, { target: { value: time } });
    expect(input).toBeInvalid();
  });
});
