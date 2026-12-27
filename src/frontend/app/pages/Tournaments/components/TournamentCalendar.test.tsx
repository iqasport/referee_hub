import React from "react";
import { fireEvent, render, screen } from "../../../utils/test-utils";
import TournamentCalendar from "./TournamentCalendar";
import { TournamentData } from "./TournamentsSection";

const mockNavigate = jest.fn();
jest.mock("../../../utils/navigationUtils", () => ({
  useNavigate: () => mockNavigate,
}));

describe("TournamentCalendar", () => {
  beforeEach(() => {
    jest.useFakeTimers().setSystemTime(new Date("2026-12-01T12:00:00Z"));
    mockNavigate.mockClear();
  });

  afterEach(() => jest.useRealTimers());

  test("shows a labeled practice on its local date with its time zone", () => {
    const onPracticeSelect = jest.fn();
    render(<TournamentCalendar tournaments={[]} practices={[{
      id: "p1",
      title: "Training",
      teamName: "Team A",
      startAt: "2027-01-01T00:30:00Z",
      timeZone: "America/Los_Angeles",
      location: "Field",
    }]} onPracticeSelect={onPracticeSelect} />);

    expect(screen.getByText("Practice: Training")).toHaveClass("tc-practice-chip");
    fireEvent.click(screen.getByRole("button", { name: "December 31: 1 event(s)" }));
    expect(screen.getByText("2026-12-31 · 16:30 (America/Los_Angeles) · Team A · Field")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: /Practice: Training/ }));
    expect(onPracticeSelect).toHaveBeenCalledWith("p1");
    expect(mockNavigate).not.toHaveBeenCalled();
  });

  test("keeps tournament navigation when practices are present", () => {
    const tournament: TournamentData = {
      id: "t1", title: "Cup", description: "", startDate: "2026-12-31",
      endDate: "2026-12-31", type: undefined, country: "", location: "", isPrivate: false,
    };
    render(<TournamentCalendar tournaments={[tournament]} practices={[{
      id: "p1", title: "Training", teamName: "Team A",
      startAt: "2026-12-31T12:00:00Z", timeZone: "UTC",
    }]} />);

    fireEvent.click(screen.getByRole("button", { name: "December 31: 2 event(s)" }));
    fireEvent.click(screen.getByRole("button", { name: /Cup/ }));
    expect(mockNavigate).toHaveBeenCalledWith("/tournaments/t1");
  });
});
