import { baseApi as api } from "./baseApi";
export const addTagTypes = ["Referee"] as const;
const injectedRtkApi = api
  .enhanceEndpoints({
    addTagTypes,
  })
  .injectEndpoints({
    endpoints: (build) => ({
      reportTestQuestion: build.mutation<ReportTestQuestionApiResponse, ReportTestQuestionApiArg>({
        query: (queryArg) => ({
          url: `/api/v2/referees/me/tests/${queryArg.testId}/question-reports`,
          method: "POST",
          body: queryArg.reportTestQuestionRequest,
        }),
        invalidatesTags: ["Referee"],
      }),
    }),
    overrideExisting: false,
  });
export { injectedRtkApi as questionReportsApi };
export type ReportTestQuestionApiResponse = unknown;
export type ReportTestQuestionApiArg = {
  testId: string;
  reportTestQuestionRequest: ReportTestQuestionRequest;
};
export type ReportTestQuestionRequest = {
  /** The question identifier returned when the test was started. */
  questionId: number;
  /** The issue reported by the referee. */
  description: string;
};
export const { useReportTestQuestionMutation } = injectedRtkApi;
