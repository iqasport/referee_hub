import { act, fireEvent, render, screen } from "@testing-library/react";
import React, { createRef } from "react";
import { useGetTournamentInvitesQuery } from "../../../store/serviceApi";
import VolunteerRegistrationsModal, { VolunteerRegistrationsModalRef } from "./VolunteerRegistrationsModal";
import { createVolunteerCsv } from "./volunteerExport";

jest.mock("../../../store/serviceApi", () => ({
  useGetTournamentInvitesQuery: jest.fn(),
  useRespondToInviteMutation: () => [jest.fn()],
}));
jest.mock("./volunteerExport", () => ({ createVolunteerCsv: jest.fn(() => "csv") }));

const mockInvites = useGetTournamentInvitesQuery as jest.Mock;
const mockCreateCsv = createVolunteerCsv as jest.Mock;

describe("VolunteerRegistrationsModal CSV download", () => {
  const teams = [{ teamId: "T_1", teamName: "Team One" }];
  const openModal = () => {
    const ref = createRef<VolunteerRegistrationsModalRef>();
    render(<VolunteerRegistrationsModal ref={ref} teams={teams} />);
    act(() => ref.current?.open("TR_1", "Test Cup"));
  };

  beforeEach(() => {
    jest.clearAllMocks();
  });

  it("downloads approved volunteer registrations", () => {
    const invites = [
      { participantType: "referee", participantId: "U_1", status: "approved" },
      { participantType: "referee", participantId: "U_2", status: "pending" },
      { participantType: "team", participantId: "T_1", status: "approved" },
    ];
    mockInvites.mockReturnValue({ data: invites, refetch: jest.fn() });
    const createUrl = jest.fn(() => "blob:test");
    const revokeUrl = jest.fn();
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createUrl });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: revokeUrl });
    const click = jest.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(jest.fn());

    openModal();
    fireEvent.click(screen.getByRole("button", { name: "Download CSV" }));

    expect(mockCreateCsv).toHaveBeenCalledWith(invites.slice(0, 2), teams);
    expect(createUrl).toHaveBeenCalledWith(expect.any(Blob));
    expect(click).toHaveBeenCalledTimes(1);
    expect(revokeUrl).toHaveBeenCalledWith("blob:test");
    click.mockRestore();
  });

  it("does not offer download when no referees are approved", () => {
    mockInvites.mockReturnValue({
      data: [{ participantType: "referee", participantId: "U_1", status: "pending" }],
      refetch: jest.fn(),
    });
    openModal();
    expect(screen.queryByRole("button", { name: "Download CSV" })).not.toBeInTheDocument();
  });

  it.each(["isFetching", "isError"])("disables download when %s", (state) => {
    mockInvites.mockReturnValue({
      data: [{ participantType: "referee", participantId: "U_1", status: "approved" }],
      refetch: jest.fn(),
      [state]: true,
    });
    openModal();
    expect(screen.getByRole("button", { name: "Download CSV" })).toBeDisabled();
    expect(screen.queryByText("Failed to load volunteer registrations. Please try again.") !== null).toBe(state === "isError");
  });

  it("shows an error when the export fails", () => {
    mockInvites.mockReturnValue({
      data: [{ participantType: "referee", participantId: "U_1", status: "approved" }],
      refetch: jest.fn(),
    });
    mockCreateCsv.mockImplementationOnce(() => { throw new Error("Export failed"); });
    const consoleError = jest.spyOn(console, "error").mockImplementation(jest.fn());
    openModal();
    fireEvent.click(screen.getByRole("button", { name: "Download CSV" }));
    expect(screen.getByText("Failed to download volunteer registrations. Please try again.")).toBeInTheDocument();
    consoleError.mockRestore();
  });
});
