import { baseApi as api } from "./baseApi";
export const addTagTypes = ["Practice", "PracticeInvitation"] as const;
const injectedRtkApi = api
  .enhanceEndpoints({
    addTagTypes,
  })
  .injectEndpoints({
    endpoints: (build) => ({
      getPractices: build.query<GetPracticesApiResponse, GetPracticesApiArg>({
        query: () => ({ url: `/api/v2/practices` }),
        providesTags: ["Practice"],
      }),
      getPractice: build.query<GetPracticeApiResponse, GetPracticeApiArg>({
        query: (queryArg) => ({ url: `/api/v2/practices/${queryArg.practiceId}` }),
        providesTags: ["Practice"],
      }),
      updatePracticeResponse: build.mutation<
        UpdatePracticeResponseApiResponse,
        UpdatePracticeResponseApiArg
      >({
        query: (queryArg) => ({
          url: `/api/v2/practices/${queryArg.practiceId}/response`,
          method: "PUT",
          body: queryArg.updatePracticeResponseRequest,
        }),
        invalidatesTags: ["Practice"],
      }),
      updatePracticeReminder: build.mutation<
        UpdatePracticeReminderApiResponse,
        UpdatePracticeReminderApiArg
      >({
        query: (queryArg) => ({
          url: `/api/v2/practices/${queryArg.practiceId}/reminder`,
          method: "PUT",
          body: queryArg.updatePracticeReminderRequest,
        }),
        invalidatesTags: ["Practice"],
      }),
      invitePracticeGuest: build.mutation<
        InvitePracticeGuestApiResponse,
        InvitePracticeGuestApiArg
      >({
        query: (queryArg) => ({
          url: `/api/v2/teams/${queryArg.teamId}/practices/${queryArg.practiceId}/guests`,
          method: "POST",
          body: queryArg.invitePracticeGuestRequest,
        }),
        invalidatesTags: ["Practice"],
      }),
      joinPractice: build.mutation<JoinPracticeApiResponse, JoinPracticeApiArg>({
        query: (queryArg) => ({
          url: `/api/v2/practices/join`,
          method: "POST",
          body: queryArg.joinPracticeRequest,
        }),
        invalidatesTags: ["Practice"],
      }),
      getPracticeAttendance: build.query<
        GetPracticeAttendanceApiResponse,
        GetPracticeAttendanceApiArg
      >({
        query: (queryArg) => ({
          url: `/api/v2/teams/${queryArg.teamId}/practices/${queryArg.practiceId}/attendance`,
        }),
        providesTags: ["Practice"],
      }),
      cancelPractice: build.mutation<CancelPracticeApiResponse, CancelPracticeApiArg>({
        query: (queryArg) => ({
          url: `/api/v2/teams/${queryArg.teamId}/practices/${queryArg.practiceId}`,
          method: "DELETE",
          params: { includeFuture: queryArg.includeFuture },
        }),
        invalidatesTags: ["Practice"],
      }),
      updatePractice: build.mutation<UpdatePracticeApiResponse, UpdatePracticeApiArg>({
        query: (queryArg) => ({
          url: `/api/v2/teams/${queryArg.teamId}/practices/${queryArg.practiceId}`,
          method: "PUT",
          body: queryArg.updateTeamPracticeRequest,
        }),
        invalidatesTags: ["Practice"],
      }),
      createPractices: build.mutation<CreatePracticesApiResponse, CreatePracticesApiArg>({
        query: (queryArg) => ({
          url: `/api/v2/teams/${queryArg.teamId}/practices`,
          method: "POST",
          body: queryArg.createTeamPracticeRequest,
        }),
        invalidatesTags: ["Practice"],
      }),
      createPracticeInvitationLink: build.mutation<
        CreatePracticeInvitationLinkApiResponse,
        CreatePracticeInvitationLinkApiArg
      >({
        query: (queryArg) => ({
          url: `/api/v2/teams/${queryArg.teamId}/practices/${queryArg.practiceId}/invitation-link`,
          method: "POST",
        }),
        invalidatesTags: ["PracticeInvitation"],
      }),
    }),
    overrideExisting: false,
  });
export { injectedRtkApi as teamPracticesApi };
export type GetPracticesApiResponse = /** status 200 Success */ PracticeViewModel[];
export type GetPracticesApiArg = void;
export type GetPracticeApiResponse = /** status 200 Success */ PracticeViewModel;
export type GetPracticeApiArg = {
  practiceId: string;
};
export type UpdatePracticeResponseApiResponse = /** status 204 No Content */ void;
export type UpdatePracticeResponseApiArg = {
  practiceId: string;
  updatePracticeResponseRequest: UpdatePracticeResponseRequest;
};
export type UpdatePracticeReminderApiResponse = /** status 204 No Content */ void;
export type UpdatePracticeReminderApiArg = {
  practiceId: string;
  updatePracticeReminderRequest: UpdatePracticeReminderRequest;
};
export type InvitePracticeGuestApiResponse = /** status 204 No Content */ void;
export type InvitePracticeGuestApiArg = {
  teamId: string;
  practiceId: string;
  invitePracticeGuestRequest: InvitePracticeGuestRequest;
};
export type JoinPracticeApiResponse = /** status 200 Success */ PracticeViewModel;
export type JoinPracticeApiArg = {
  joinPracticeRequest: JoinPracticeRequest;
};
export type GetPracticeAttendanceApiResponse =
  /** status 200 Success */ PracticeAttendeeViewModel[];
export type GetPracticeAttendanceApiArg = {
  teamId: string;
  practiceId: string;
};
export type CancelPracticeApiResponse = /** status 204 No Content */ void;
export type CancelPracticeApiArg = {
  teamId: string;
  practiceId: string;
  includeFuture?: boolean;
};
export type UpdatePracticeApiResponse = /** status 204 No Content */ void;
export type UpdatePracticeApiArg = {
  teamId: string;
  practiceId: string;
  updateTeamPracticeRequest: UpdateTeamPracticeRequest;
};
export type CreatePracticesApiResponse = /** status 201 Created */ string[];
export type CreatePracticesApiArg = {
  teamId: string;
  createTeamPracticeRequest: CreateTeamPracticeRequest;
};
export type CreatePracticeInvitationLinkApiResponse =
  /** status 200 Success */ PracticeInvitationLinkResponse;
export type CreatePracticeInvitationLinkApiArg = {
  teamId: string;
  practiceId: string;
};
export type PracticeResponse = "Yes" | "No" | "Maybe";
export type PracticeViewModel = {
  id: string;
  teamId: string;
  teamName: string;
  name: string;
  description?: string | null;
  location?: string | null;
  startsAt: string;
  endsAt: string;
  timeZone: string;
  isGuest: boolean;
  isManager: boolean;
  response?: PracticeResponse;
  reminderMinutes?: number | null;
  remindByEmail: boolean;
  remindInApp: boolean;
  goingCount: number;
  maybeCount: number;
  notGoingCount: number;
};
export type ProblemDetails = {
  type?: string | null;
  title?: string | null;
  status?: number | null;
  detail?: string | null;
  instance?: string | null;
  [key: string]: any;
};
export type UpdatePracticeResponseRequest = {
  response: PracticeResponse;
};
export type UpdatePracticeReminderRequest = {
  reminderMinutes?: number | null;
  remindByEmail?: boolean;
  remindInApp?: boolean;
};
export type InvitePracticeGuestRequest = {
  email: string;
};
export type JoinPracticeRequest = {
  token: string;
};
export type PracticeAttendeeViewModel = {
  userId: string;
  firstName?: string | null;
  lastName?: string | null;
  isGuest: boolean;
  response?: PracticeResponse;
};
export type UpdateTeamPracticeRequest = {
  name: string;
  description?: string | null;
  location?: string | null;
  date: string;
  time: string;
  durationMinutes: number;
  timeZone: string;
  includeFuture?: boolean;
  includeAll?: boolean;
};
export type CreateTeamPracticeRequest = {
  name: string;
  description?: string | null;
  location?: string | null;
  date: string;
  time: string;
  durationMinutes: number;
  timeZone: string;
  repeatUntil?: string | null;
};
export type PracticeInvitationLinkResponse = {
  token?: string | null;
  expiresAt?: string;
};
export const {
  useGetPracticesQuery,
  useGetPracticeQuery,
  useUpdatePracticeResponseMutation,
  useUpdatePracticeReminderMutation,
  useInvitePracticeGuestMutation,
  useJoinPracticeMutation,
  useGetPracticeAttendanceQuery,
  useCancelPracticeMutation,
  useUpdatePracticeMutation,
  useCreatePracticesMutation,
  useCreatePracticeInvitationLinkMutation,
} = injectedRtkApi;
