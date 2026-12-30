import React from "react";
import { render, screen } from "@testing-library/react";
import TournamentCard from "./TournamentCard";

describe("TournamentCard", () => {
  const baseProps = {
    title: "Spring Cup",
    description: "Competitive weekend tournament",
    startDate: "2026-05-10",
    endDate: "2026-05-11",
    type: "Club" as const,
    country: "Spain",
    location: "Madrid",
  };

  it("renders volunteer registration badge when enabled", () => {
    render(<TournamentCard {...baseProps} showVolunteerRegistrationBadge={true} />);

    expect(screen.getByText("Searching for volunteers")).toBeInTheDocument();
  });

  it("does not render volunteer registration badge when disabled", () => {
    render(<TournamentCard {...baseProps} showVolunteerRegistrationBadge={false} />);

    expect(screen.queryByText("Searching for volunteers")).not.toBeInTheDocument();
  });

  it.each([
    ["National", "National Teams", "tt-national"],
    ["Club", "Club Teams", "tt-club"],
    ["Fantasy", "Fantasy Teams", "tt-fantasy"],
    ["Youth", "Youth Teams", "tt-youth"],
  ] as const)("renders a %s type badge with its color class", (type, label, className) => {
    render(<TournamentCard {...baseProps} type={type} />);

    const badge = screen.getByText(label);
    expect(badge).toHaveClass("card-type", className);
  });

  it("falls back to a neutral badge when the type is unknown", () => {
    render(<TournamentCard {...baseProps} type={undefined} />);

    expect(screen.getByText("Unknown")).toHaveClass("card-type", "tt-unknown");
  });
});
