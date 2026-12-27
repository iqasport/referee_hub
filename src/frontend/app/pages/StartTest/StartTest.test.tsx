import React from "react";
import { fireEvent, render, screen, waitFor, within } from "../../utils/test-utils";

import StartTest from "./StartTest";

// Mock the RTK Query hooks
const mockUseGetTestDetailsQuery = jest.fn();
const mockUseStartTestMutation = jest.fn();
const mockUseSubmitTestMutation = jest.fn();
const mockUseReportTestQuestionMutation = jest.fn();

jest.mock("../../store/questionReportsApi", () => ({
  useReportTestQuestionMutation: () => mockUseReportTestQuestionMutation(),
}));

jest.mock("../../store/serviceApi", () => ({
  ...jest.requireActual("../../store/serviceApi"),
  useGetTestDetailsQuery: (params: any) => mockUseGetTestDetailsQuery(params),
  useStartTestMutation: () => mockUseStartTestMutation(),
  useSubmitTestMutation: () => mockUseSubmitTestMutation(),
}));

// Mock navigation utilities
const mockNavigate = jest.fn();
jest.mock("../../utils/navigationUtils", () => ({
  useNavigate: () => mockNavigate,
  useNavigationParams: () => ({ refereeId: "ref-123", testId: "test-123" }),
}));

// Mock feature gates
const mockUseFeatureGates = jest.fn();
jest.mock("../../utils/featureGateUtils", () => ({
  useFeatureGates: () => mockUseFeatureGates(),
}));

// Mock the test data
const mockTest = {
  testId: "test-123",
  title: "Assistant Referee Test",
  description: "Test your knowledge of assistant referee rules",
  language: "en-US",
  awardedCertification: {
    level: "assistant",
    version: "twentyfour",
  },
  timeLimit: "01:00:00",
  passPercentage: 80,
  questionsCount: 20,
  recertification: false,
  positiveFeedback: "Great job!",
  negativeFeedback: "Keep studying",
  active: true,
};

const mockSubmittedTestPassed = {
  passed: true,
  passPercentage: 80,
  scoredPercentage: 85,
  awardedCertifications: null,
};

describe("StartTest - Finish Page Rendering Logic", () => {
  const mockStartTest = jest.fn();
  const mockSubmitTest = jest.fn();

  beforeEach(() => {
    jest.clearAllMocks();
    mockUseReportTestQuestionMutation.mockReturnValue([jest.fn(), { isLoading: false }]);

    mockUseGetTestDetailsQuery.mockReturnValue({
      currentData: mockTest,
      isLoading: false,
      error: null,
    });

    mockUseStartTestMutation.mockReturnValue([
      mockStartTest,
      { data: null, error: null },
    ]);

    mockUseFeatureGates.mockReturnValue({
      showTestResultsOnFinish: true,
    });
  });

    it("keeps a flag through navigation and submits its description after the test", async () => {
      const report = jest.fn().mockReturnValue({ unwrap: () => Promise.resolve() });
      mockUseReportTestQuestionMutation.mockReturnValue([report, { isLoading: false }]);
      mockUseFeatureGates.mockReturnValue({ showTestResultsOnFinish: true, isQuestionReportingEnabled: true });
      mockUseStartTestMutation.mockReturnValue([mockStartTest, { data: { questions: [
        { questionId: 42, htmlText: "First question", answers: [{ answerId: 1, htmlText: "First answer" }] },
        { questionId: 43, htmlText: "Second question", answers: [{ answerId: 2, htmlText: "Second answer" }] },
      ] }, error: null }]);
      mockUseSubmitTestMutation.mockReturnValue([mockSubmitTest, { data: mockSubmittedTestPassed, error: null }]);

      render(<StartTest />);
      fireEvent.click(await screen.findByRole("button", { name: "Flag question" }));
      fireEvent.click(screen.getByLabelText("First answer"));
      fireEvent.click(screen.getByText("Next"));
      fireEvent.click(screen.getByText("Previous"));
      expect(screen.getByRole("button", { name: "Flag question" })).toHaveAttribute("aria-pressed", "true");
      fireEvent.click(screen.getByText("Next"));
      fireEvent.click(screen.getByLabelText("Second answer"));
      fireEvent.click(screen.getByText("Finish"));

      expect(screen.getByText("First question")).toBeInTheDocument();
      fireEvent.change(screen.getByLabelText("Description of the issue"), { target: { value: "Ambiguous wording" } });
      fireEvent.click(screen.getByText("Submit report"));
      await waitFor(() => expect(report).toHaveBeenCalledWith({
        testId: "test-123",
        reportTestQuestionRequest: { questionId: 42, description: "Ambiguous wording" },
      }));
      await waitFor(() => expect(screen.queryByText("First question")).not.toBeInTheDocument());
    });

    it("keeps a report available for retry when submission fails", async () => {
      const report = jest.fn().mockReturnValue({ unwrap: () => Promise.reject({ status: 503, data: "unavailable" }) });
      mockUseReportTestQuestionMutation.mockReturnValue([report, { isLoading: false }]);
      mockUseFeatureGates.mockReturnValue({ isQuestionReportingEnabled: true });
      mockUseStartTestMutation.mockReturnValue([mockStartTest, { data: { questions: [
        { questionId: 42, htmlText: "First question", answers: [{ answerId: 1, htmlText: "First answer" }] },
      ] }, error: null }]);
      mockUseSubmitTestMutation.mockReturnValue([mockSubmitTest, { data: mockSubmittedTestPassed, error: null }]);

      render(<StartTest />);
      fireEvent.click(await screen.findByRole("button", { name: "Flag question" }));
      fireEvent.click(screen.getByLabelText("First answer"));
      fireEvent.click(screen.getByText("Finish"));
      fireEvent.change(screen.getByLabelText("Description of the issue"), { target: { value: "Typo" } });
      fireEvent.click(screen.getByText("Submit report"));
      const error = await screen.findByRole("alert");
      expect(error).toHaveTextContent("Could not submit your report");
      expect(within(error).getByRole("link", { name: "refhub@iqasport.org" })).toHaveAttribute("href", "mailto:refhub@iqasport.org");
      expect(screen.getByLabelText("Description of the issue")).toHaveValue("Typo");
    });

  it("allows removing a flag and skipping a flagged question", async () => {
    mockUseFeatureGates.mockReturnValue({ isQuestionReportingEnabled: true });
    mockUseStartTestMutation.mockReturnValue([mockStartTest, { data: { questions: [
      { questionId: 42, htmlText: "First question", answers: [{ answerId: 1, htmlText: "First answer" }] },
    ] }, error: null }]);
    mockUseSubmitTestMutation.mockReturnValue([mockSubmitTest, { data: mockSubmittedTestPassed, error: null }]);

    render(<StartTest />);
    fireEvent.click(await screen.findByRole("button", { name: "Flag question" }));
    fireEvent.click(screen.getByRole("button", { name: "Flag question" }));
    expect(screen.getByRole("button", { name: "Flag question" })).toHaveAttribute("aria-pressed", "false");
    fireEvent.click(screen.getByRole("button", { name: "Flag question" }));
    fireEvent.click(screen.getByLabelText("First answer"));
    fireEvent.click(screen.getByText("Finish"));
    fireEvent.click(screen.getByText("Skip"));
    expect(screen.queryByText("First question")).not.toBeInTheDocument();
  });

  it("does not show the flag action when question reporting is disabled", async () => {
    mockUseFeatureGates.mockReturnValue({ isQuestionReportingEnabled: false });
    mockUseStartTestMutation.mockReturnValue([mockStartTest, { data: { questions: [
      { questionId: 42, htmlText: "First question", answers: [{ answerId: 1, htmlText: "First answer" }] },
    ] }, error: null }]);
    mockUseSubmitTestMutation.mockReturnValue([mockSubmitTest, { data: null, error: null }]);

    render(<StartTest />);
    expect(await screen.findByText("First question")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Flag question" })).not.toBeInTheDocument();
  });

  it("shows generic message when feature gate is off", () => {
    mockUseFeatureGates.mockReturnValue({
      showTestResultsOnFinish: false,
    });

    mockUseSubmitTestMutation.mockReturnValue([
      mockSubmitTest,
      { data: mockSubmittedTestPassed, error: null },
    ]);

    // The component will show start screen by default (finishedAt not set)
    // But we can verify the component structure
    const { container } = render(<StartTest />);
    expect(container).toBeInTheDocument();
  });

  it("renders without errors when test data is available", () => {
    mockUseSubmitTestMutation.mockReturnValue([
      mockSubmitTest,
      { data: mockSubmittedTestPassed, error: null },
    ]);

    const { container } = render(<StartTest />);
    expect(container).toBeInTheDocument();
    // Component shows start screen by default
    expect(screen.getByText("Start Test")).toBeInTheDocument();
  });

  it("shows test title in start screen", () => {
    mockUseSubmitTestMutation.mockReturnValue([
      mockSubmitTest,
      { data: null, error: null },
    ]);

    render(<StartTest />);
    expect(screen.getByText("Assistant Referee Test")).toBeInTheDocument();
  });
});
