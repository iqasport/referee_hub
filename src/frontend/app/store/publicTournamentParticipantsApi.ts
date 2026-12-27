import { baseApi as api } from "./baseApi";
export const addTagTypes = ["Tournament"] as const;
const injectedRtkApi = api
  .enhanceEndpoints({
    addTagTypes,
  })
  .injectEndpoints({
    endpoints: (build) => ({
      getPublicTournamentParticipants: build.query<
        GetPublicTournamentParticipantsApiResponse,
        GetPublicTournamentParticipantsApiArg
      >({
        query: (queryArg) => ({
          url: `/api/v2/public/tournaments/${queryArg.tournamentId}/participants`,
        }),
        providesTags: ["Tournament"],
      }),
    }),
    overrideExisting: false,
  });
export { injectedRtkApi as publicTournamentParticipantsApi };
export type GetPublicTournamentParticipantsApiResponse =
  /** status 200 OK */ PublicTournamentParticipantsViewModel;
export type GetPublicTournamentParticipantsApiArg = {
  tournamentId: string;
};
export type PublicTournamentTeamViewModel = {
  teamId: string;
  teamName: string | null;
  logoUri?: string | null;
};
export type PublicTournamentParticipantsViewModel = {
  teamCount: number;
  playerCount: number;
  teams: PublicTournamentTeamViewModel[] | null;
};
export type ProblemDetails = {
  type?: string | null;
  title?: string | null;
  status?: number | null;
  detail?: string | null;
  instance?: string | null;
  [key: string]: any;
};
export const { useGetPublicTournamentParticipantsQuery } = injectedRtkApi;
