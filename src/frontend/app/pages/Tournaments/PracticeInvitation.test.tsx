import React from "react";
import { render as rtlRender } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { fireEvent, screen } from "../../utils/test-utils";
import PracticeInvitation from "./PracticeInvitation";

const mockUser = jest.fn();
const mockJoin = jest.fn();
jest.mock("../../CurrentUserContext", () => ({ useCurrentUser: () => mockUser() }));
jest.mock("../../store/teamPracticesApi", () => ({
  useJoinPracticeMutation: () => [mockJoin, { isLoading: false }],
  useGetPracticeQuery: () => ({ isFetching: false, isError: true }),
}));
jest.mock("./components/PracticeList", () => () => null);

const showInvitation = () => rtlRender(
  <MemoryRouter initialEntries={["/practice-invitation#protected-token"]}><PracticeInvitation /></MemoryRouter>
);

test("preserves the invitation through sign-in and account creation without joining anonymously", () => {
  mockUser.mockReturnValue({ isAnonymous: true });
  showInvitation();
  expect(screen.getByRole("link", { name: "Sign in" })).toHaveAttribute("href", "/sign_in?returnUrl=%2Fpractice-invitation%23protected-token");
  expect(screen.getByRole("link", { name: "Create account" })).toHaveAttribute("href", "/sign_up?returnUrl=%2Fpractice-invitation%23protected-token");
  expect(screen.queryByRole("button", { name: "Join practice" })).not.toBeInTheDocument();
});

test("requires explicit acceptance and reports rejected invitations", async () => {
  mockUser.mockReturnValue({ currentUser: { userId: "U_1" }, isAnonymous: false });
  mockJoin.mockReturnValue({ unwrap: () => Promise.reject(new Error("expired")) });
  showInvitation();
  expect(mockJoin).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Join practice" }));
  expect(mockJoin).toHaveBeenCalledWith({ joinPracticeRequest: { token: "protected-token" } });
  expect(await screen.findByRole("alert")).toHaveTextContent("invitation may be invalid");
});
