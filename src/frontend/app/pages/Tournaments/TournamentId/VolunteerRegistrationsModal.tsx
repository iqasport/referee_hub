import { Dialog, DialogPanel, DialogTitle } from "@headlessui/react";
import { useState, forwardRef, useImperativeHandle, useMemo } from "react";
import React from "react";
import {
  useGetTournamentInvitesQuery,
  useRespondToInviteMutation,
  TournamentInviteViewModel,
  TournamentParticipantViewModel,
} from "../../../store/serviceApi";
import StatusBadge from "../../../components/StatusBadge";
import ActionButtonPair from "../../../components/ActionButtonPair";
import CustomAlert from "../../../components/CustomAlert";
import { useAlert } from "../../../hooks/useAlert";
import { isRefereeInvite } from "./inviteUtils";
import { createVolunteerCsv } from "./volunteerExport";

export interface VolunteerRegistrationsModalRef {
  open: (tournamentId: string, tournamentName: string) => void;
}

interface VolunteerRegistrationsModalProps {
  teams: TournamentParticipantViewModel[];
}

type VolunteerObservation = {
  positions?: string[];
  excitement?: number;
  experience?: number;
  affiliatedTeamId?: string;
  associatedTeamIds?: string[];
};

type TournamentInviteWithVolunteer = Omit<TournamentInviteViewModel, "participantType"> & {
  observations?: string | null;
  participantType?: "team" | "referee";
};

function parseVolunteerObservation(raw?: string | null): VolunteerObservation | null {
  if (!raw) return null;
  try {
    return JSON.parse(raw) as VolunteerObservation;
  } catch {
    return null;
  }
}

const VolunteerRegistrationsModal = forwardRef<VolunteerRegistrationsModalRef, VolunteerRegistrationsModalProps>(({ teams }, ref) => {
  const { alertState, showAlert, hideAlert } = useAlert();
  const [isOpen, setIsOpen] = useState(false);
  const [tournamentId, setTournamentId] = useState<string>("");
  const [tournamentName, setTournamentName] = useState<string>("");
  const [selectedInvite, setSelectedInvite] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const { data: invites, refetch, isFetching, isError } = useGetTournamentInvitesQuery(
    { tournamentId },
    { skip: !tournamentId }
  );

  const [respondToInvite] = useRespondToInviteMutation();

  useImperativeHandle(ref, () => ({
    open: (tournId: string, tournName: string) => {
      setTournamentId(tournId);
      setTournamentName(tournName);
      setSelectedInvite(null);
      setIsOpen(true);
    },
  }));

  const volunteerInvites = useMemo(() => {
    if (!invites) return [];
    return invites.filter(isRefereeInvite);
  }, [invites]);

  const hasApprovedVolunteers = volunteerInvites.some((invite) => invite.status === "approved");

  function downloadCSV() {
    try {
      const csv = createVolunteerCsv(volunteerInvites, teams);
      const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8;" }));
      try {
        const link = document.createElement("a");
        const date = new Date().toISOString().split("T")[0].replace(/-/g, "");
        link.href = url;
        link.download = `${tournamentName.replace(/[^a-zA-Z0-9]/g, "_")}_volunteers_${date}.csv`;
        link.click();
      } finally {
        URL.revokeObjectURL(url);
      }
    } catch {
      console.error("Failed to download volunteer registrations.");
      showAlert("Failed to download volunteer registrations. Please try again.", "error");
    }
  }

  function close() {
    setIsOpen(false);
    setSelectedInvite(null);
  }

  async function handleDecision(participantId: string, participantName: string, approved: boolean) {
    setIsSubmitting(true);
    try {
      await respondToInvite({
        tournamentId,
        participantId,
        inviteResponseModel: { approved },
      }).unwrap();
      showAlert(
        approved
          ? `Successfully approved ${participantName}'s registration!`
          : `Successfully denied ${participantName}'s registration.`,
        "success"
      );
      refetch();
      setSelectedInvite(null);
    } catch (error) {
      console.error(approved ? "Failed to approve:" : "Failed to deny:", error);
      showAlert(approved ? "Failed to approve. Please try again." : "Failed to deny. Please try again.", "error");
    } finally {
      setIsSubmitting(false);
    }
  }

  const selectedInviteData = volunteerInvites.find((i) => i.participantId === selectedInvite);
  const selectedInviteWithVolunteer = selectedInviteData as TournamentInviteWithVolunteer | undefined;

  function getPendingLabel(invite: TournamentInviteViewModel): string {
    if (invite.tournamentManagerApproval?.status === "pending") return "Awaiting your review";
    if (invite.participantApproval?.status === "pending") return "Awaiting participant response";
    return "Pending";
  }


  return (
    <>
      {alertState.isVisible && (
        <CustomAlert
          message={alertState.message}
          type={alertState.type}
          onClose={hideAlert}
        />
      )}
      <Dialog open={isOpen} as="div" className="relative z-50" onClose={close}>
        <div
          className="fixed inset-0"
          style={{ backgroundColor: "rgba(0, 0, 0, 0.3)" }}
          aria-hidden="true"
        />
        <div className="fixed inset-0 flex items-center justify-center p-4 overflow-y-auto">
          <DialogPanel className="relative w-full max-w-2xl rounded-xl bg-white shadow-xl my-8 max-h-screen overflow-hidden flex flex-col">
            <div className="p-6 border-b border-gray-200">
              <div className="flex items-center justify-between">
                <DialogTitle as="h3" className="text-xl font-semibold text-gray-900">
                  {selectedInvite ? "Volunteer Registration Details" : "Volunteer Registrations"}
                </DialogTitle>
                <button
                  onClick={close}
                  className="text-gray-400 hover:text-gray-600"
                  style={{ fontSize: "24px", lineHeight: 1 }}
                >
                  ×
                </button>
              </div>
              {selectedInvite && (
                <button
                  onClick={() => setSelectedInvite(null)}
                  className="text-blue-600 text-sm mt-2 hover:underline"
                >
                  ← Back to list
                </button>
              )}

            </div>

            <div className="p-6 overflow-y-auto" style={{ maxHeight: "60vh" }}>
              {selectedInvite && selectedInviteData ? (
                <div>
                  <div className="bg-gray-50 rounded-lg p-4 mb-4">
                    <p className="text-sm text-gray-600 mb-1">Participant</p>
                    <p className="text-lg font-semibold text-gray-900">
                      {selectedInviteData.participantName}
                    </p>
                    <p className="text-sm text-gray-600 mt-1">Type: {selectedInviteData.participantType}</p>
                  </div>

                  {selectedInviteWithVolunteer?.participantType === "referee" && (() => {
                    const observation = parseVolunteerObservation(selectedInviteWithVolunteer.observations);
                    return (
                      <div className="bg-gray-50 rounded-lg p-4 mb-4">
                        <p className="text-sm text-gray-600 mb-1">Volunteer Details</p>
                        <p className="text-sm text-gray-900">Positions: {(observation?.positions || []).join(", ") || "Not provided"}</p>
                        <p className="text-sm text-gray-900">Excitement: {observation?.excitement ?? "Not provided"}</p>
                        <p className="text-sm text-gray-900">Experience: {observation?.experience ?? "Not provided"}</p>
                      </div>
                    );
                  })()}

                  <div className="bg-gray-50 rounded-lg p-4 mb-4">
                    <p className="text-sm text-gray-600 mb-1">Request Submitted</p>
                    <p className="text-sm font-semibold text-gray-900">
                      {new Date(selectedInviteData.createdAt).toLocaleDateString("en-US", {
                        month: "short",
                        day: "numeric",
                        year: "numeric",
                        hour: "2-digit",
                        minute: "2-digit",
                      })}
                    </p>
                  </div>

                  <div className="bg-gray-50 rounded-lg p-4 mb-6">
                    <p className="text-sm text-gray-600 mb-2">Status</p>
                    <div className="flex items-center">
                      <StatusBadge status={selectedInviteData.status || "unknown"} />
                      {selectedInviteData.status !== "pending" &&
                        selectedInviteData.tournamentManagerApproval?.date && (
                          <span className="text-xs text-gray-600 ml-2">
                            on{" "}
                            {new Date(
                              selectedInviteData.tournamentManagerApproval.date
                            ).toLocaleDateString("en-US", {
                              month: "short",
                              day: "numeric",
                            })}
                          </span>
                        )}
                    </div>
                  </div>

                  {selectedInviteData.status === "pending" &&
                    selectedInviteData.tournamentManagerApproval?.status === "pending" && (
                      <ActionButtonPair
                        onAccept={() =>
                          handleDecision(
                            selectedInviteData.participantId,
                            selectedInviteData.participantName || "",
                            true
                          )
                        }
                        onDecline={() =>
                          handleDecision(
                            selectedInviteData.participantId,
                            selectedInviteData.participantName || "",
                            false
                          )
                        }
                        isLoading={isSubmitting}
                        acceptLabel="Approve"
                        declineLabel="Deny"
                        loadingLabel="Processing..."
                      />
                    )}

                  {selectedInviteData.status === "pending" &&
                    selectedInviteData.tournamentManagerApproval?.status === "approved" &&
                    selectedInviteData.participantApproval?.status === "pending" && (
                      <div className="bg-blue-50 border border-blue-200 rounded-lg p-4">
                        <p className="text-sm text-blue-800">
                          ⏳ Waiting for the participant to accept or decline this invitation.
                        </p>
                      </div>
                    )}
                </div>
              ) : (
                <>
                  {isError && (
                    <p className="text-red-600 mb-4">Failed to load volunteer registrations. Please try again.</p>
                  )}
                  {hasApprovedVolunteers && (
                    <div className="mb-4 flex justify-end">
                      <button
                        type="button"
                        onClick={downloadCSV}
                        disabled={isFetching || isError}
                        className="px-4 py-2 bg-green text-white rounded-lg hover:bg-green-darker transition-colors disabled:opacity-50"
                      >
                        Download CSV
                      </button>
                    </div>
                  )}
                  {volunteerInvites.length > 0 ? (
                    <div>
                      {volunteerInvites.map((invite) => (
                        <div
                          key={invite.participantId}
                          className="border border-gray-200 rounded-lg p-4 mb-3 hover:shadow-md"
                        >
                          <div
                            className="flex items-center justify-between cursor-pointer"
                            onClick={() => setSelectedInvite(invite.participantId)}
                          >
                            <div>
                              <h4 className="font-semibold text-gray-900">
                                {invite.participantName}
                              </h4>
                              <p className="text-sm text-gray-600">
                                Requested{" "}
                                {new Date(invite.createdAt).toLocaleDateString("en-US", {
                                  month: "short",
                                  day: "numeric",
                                  year: "numeric",
                                })}
                              </p>
                              {invite.status === "pending" && (
                                <p className="text-xs text-amber-700 mt-0.5">{getPendingLabel(invite)}</p>
                              )}
                            </div>
                            <StatusBadge status={invite.status || "unknown"} />
                          </div>
                        </div>
                      ))}
                    </div>
                  ) : (
                    <p className="text-gray-600 text-center py-8">No volunteer registrations yet.</p>
                  )}
                </>
              )}
            </div>
          </DialogPanel>
        </div>
      </Dialog>
    </>
  );
});

VolunteerRegistrationsModal.displayName = "VolunteerRegistrationsModal";

export default VolunteerRegistrationsModal;
