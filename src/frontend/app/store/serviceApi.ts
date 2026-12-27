import { generatedServiceApi } from "./generatedServiceApi";
import type { TeamGroupAffiliation } from "./generatedServiceApi";

export * from "./generatedServiceApi";
export {
  useSetAutoApprovePlayerRequestsMutation as useSetTeamAutoApprovePlayerRequestsMutation,
  useInvitePlayerMutation as useCreateTeamInviteMutation,
  useRevokeInviteMutation as useRevokeTeamInviteMutation,
  useRespondToPendingInviteMutation as useRespondToPendingTeamInviteMutation,
} from "./generatedServiceApi";
export type {
  SetAutoApprovePlayerRequestsApiResponse as SetTeamAutoApprovePlayerRequestsApiResponse,
  SetAutoApprovePlayerRequestsApiArg as SetTeamAutoApprovePlayerRequestsApiArg,
  InvitePlayerApiResponse as CreateTeamInviteApiResponse,
  InvitePlayerApiArg as CreateTeamInviteApiArg,
  RevokeInviteApiResponse as RevokeTeamInviteApiResponse,
  RevokeInviteApiArg as RevokeTeamInviteApiArg,
  RespondToPendingInviteApiResponse as RespondToPendingTeamInviteApiResponse,
  RespondToPendingInviteApiArg as RespondToPendingTeamInviteApiArg,
} from "./generatedServiceApi";

export const serviceApi = generatedServiceApi.enhanceEndpoints({
  addTagTypes: ["NgbTransfer", "NgbTransferSettings"],
  endpoints: {
    updateCurrentReferee: {
      invalidatesTags: ["Referee", "User", "TeamManagement"],
    },
    getTeamManagement: {
      providesTags: (_result, _error, { teamId }) => [{ type: "TeamManagement", id: teamId }],
    },
    setAutoApprovePlayerRequests: {
      invalidatesTags: (_result, _error, { teamId }) => [{ type: "TeamManagement", id: teamId }],
    },
    addTeamManagerToTeam: {
      invalidatesTags: ["TeamManagement", "Team"],
    },
    invitePlayer: {
      invalidatesTags: (_result, _error, { teamId }) => [{ type: "TeamManagement", id: teamId }],
    },
    revokeInvite: {
      invalidatesTags: (_result, _error, { teamId }) => [{ type: "TeamManagement", id: teamId }],
    },
    respondToPendingInvite: {
      invalidatesTags: (_result, _error, { teamId }) => [
        { type: "TeamManagement", id: teamId },
        "User",
        "Team",
      ],
    },
    removePlayer: {
      invalidatesTags: (_result, _error, { teamId }) => [{ type: "TeamManagement", id: teamId }, "Team"],
    },
    getMyTeamInvites: { providesTags: ["User", "TeamManagement"] },
    getMyTeamHistory: { providesTags: ["User", "TeamManagement"] },
    getUserTeamHistory: { providesTags: ["User", "TeamManagement"] },
    respondToTeamInvite: { invalidatesTags: ["User", "TeamManagement", "Team"] },
    cancelMyTeamInvite: { invalidatesTags: ["User", "TeamManagement", "Team"] },
    getNgbTransfers: {
      providesTags: (_result, _error, { ngb }) => [{ type: "NgbTransfer", id: ngb }],
    },
    approveNgbTransfer: {
      invalidatesTags: (_result, _error, { ngb }) => [{ type: "NgbTransfer", id: ngb }],
    },
    rejectNgbTransfer: {
      invalidatesTags: (_result, _error, { ngb }) => [{ type: "NgbTransfer", id: ngb }],
    },
    getNgbTransferSettings: {
      providesTags: (_result, _error, { ngb }) => [{ type: "NgbTransferSettings", id: ngb }],
    },
    updateNgbTransferSettings: {
      invalidatesTags: (_result, _error, { ngb }) => [{ type: "NgbTransferSettings", id: ngb }],
      async onQueryStarted({ ngb, ngbTransferSettingsRequest }, { dispatch, queryFulfilled }) {
        const value = ngbTransferSettingsRequest.autoApproveInternalTransfers;
        const patch = value === undefined ? undefined : dispatch(
          serviceApi.util.updateQueryData("getNgbTransferSettings", { ngb }, (draft) => {
            draft.autoApproveInternalTransfers = value;
          })
        );
        try {
          await queryFulfilled;
        } catch {
          patch?.undo();
        }
      },
    },
  },
});

export const useGetEligibleNgbsQuery = (
  _arg: { groupAffiliations: TeamGroupAffiliation[] },
  options?: Parameters<typeof serviceApi.endpoints.getNgbs.useQuery>[1]
) => {
  const result = serviceApi.endpoints.getNgbs.useQuery({ skipPaging: true }, options);

  return {
    ...result,
    data: result.data?.items?.map(ngb => ngb.countryCode)
      .filter((id): id is string => typeof id === "string") ?? [],
  };
};
