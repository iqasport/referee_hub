import React, { useState } from "react";
import { DateTime } from "luxon";
import EditPracticeModal from "./EditPracticeModal";
import PracticeReminderForm from "./PracticeReminderForm";
import {
  PracticeResponse,
  PracticeViewModel,
  useCancelPracticeMutation,
  useGetPracticeAttendanceQuery,
  useInvitePracticeGuestMutation,
  useUpdatePracticeResponseMutation,
} from "../../../store/teamPracticesApi";

interface PracticeListProps {
  practices: PracticeViewModel[];
  cacheScope: string;
}

const PracticeAttendance: React.FC<{ practice: PracticeViewModel; cacheScope: string }> = ({ practice, cacheScope }) => {
  const args = { teamId: practice.teamId, practiceId: practice.id, cacheScope };
  const { currentData, isFetching, isError } = useGetPracticeAttendanceQuery(
    args,
    { refetchOnMountOrArgChange: true }
  );
  if (isFetching) return <div role="status">Loading attendance...</div>;
  if (isError) return <div role="alert">Could not load attendance.</div>;
  if (!currentData) return null;

  return (
    <ul aria-label={`Attendance for ${practice.name}`}>
      {currentData.map((attendee) => (
        <li key={attendee.userId}>
          {[attendee.firstName, attendee.lastName].filter(Boolean).join(" ") || "Unnamed attendee"}
          {attendee.isGuest && " · Guest"}: {attendee.response || "Not answered"}
        </li>
      ))}
    </ul>
  );
};

const PracticeItem: React.FC<{ practice: PracticeViewModel; cacheScope: string }> = ({ practice, cacheScope }) => {
  const [updateResponse, { isLoading: isResponding }] = useUpdatePracticeResponseMutation();
  const [inviteGuest, { isLoading: isInviting }] = useInvitePracticeGuestMutation();
  const [cancelPractice, { isLoading: isCancelling }] = useCancelPracticeMutation();
  const [email, setEmail] = useState("");
  const [responseError, setResponseError] = useState(false);
  const [inviteStatus, setInviteStatus] = useState<"success" | "error" | null>(null);
  const [showAttendance, setShowAttendance] = useState(false);
  const [editing, setEditing] = useState(false);
  const [showReminder, setShowReminder] = useState(false);
  const [cancelError, setCancelError] = useState(false);
  const start = DateTime.fromISO(practice.startsAt, { setZone: true }).setZone(practice.timeZone);
  const end = DateTime.fromISO(practice.endsAt, { setZone: true }).setZone(practice.timeZone);

  const respond = async (response: PracticeResponse) => {
    setResponseError(false);
    try {
      await updateResponse({ practiceId: practice.id, updatePracticeResponseRequest: { response } }).unwrap();
    } catch {
      setResponseError(true);
    }
  };

  const invite = async (event: React.FormEvent) => {
    event.preventDefault();
    setInviteStatus(null);
    try {
      await inviteGuest({
        teamId: practice.teamId,
        practiceId: practice.id,
        invitePracticeGuestRequest: { email },
      }).unwrap();
      setEmail("");
      setInviteStatus("success");
    } catch {
      setInviteStatus("error");
    }
  };

  const cancel = async (includeFuture: boolean) => {
    const message = includeFuture
      ? "Cancel this practice and all later practices in this series?"
      : "Cancel this practice?";
    if (!window.confirm(message)) return;
    setCancelError(false);
    try {
      await cancelPractice({ teamId: practice.teamId, practiceId: practice.id, includeFuture }).unwrap();
    } catch {
      setCancelError(true);
    }
  };

  return (
    <article className="practice-list-item">
      <div className="practice-list-label">Practice{practice.isGuest && " · Guest"}</div>
      <h3>{practice.name}</h3>
      <div>{practice.teamName}</div>
      {start.isValid && end.isValid ? (
        <div>{start.toFormat("yyyy-MM-dd HH:mm")} – {end.toFormat("yyyy-MM-dd HH:mm")} ({practice.timeZone})</div>
      ) : (
        <div role="alert">Practice time or time zone is invalid.</div>
      )}
      {practice.location && <div>{practice.location}</div>}
      <div role="group" aria-label={`Response to ${practice.name}`}>
        <span>Your response: {practice.response || "Not answered"} </span>
        {(["Yes", "No", "Maybe"] as PracticeResponse[]).map((response) => (
          <button key={response} type="button" disabled={isResponding}
            aria-pressed={practice.response === response} onClick={() => respond(response)}>
            {response}
          </button>
        ))}
      </div>
      {responseError && <div role="alert">Could not save your response. Please try again.</div>}
      <button type="button" aria-expanded={showReminder} onClick={() => setShowReminder(!showReminder)}>
        {showReminder ? "Hide reminder" : "Set reminder"}
      </button>
      {showReminder && <PracticeReminderForm practice={practice} />}
      {practice.isManager && (
        <>
          <button type="button" onClick={() => setEditing(true)}>Edit practice</button>
          {editing && <EditPracticeModal practice={practice} onClose={() => setEditing(false)} />}
          <button type="button" aria-expanded={showAttendance} onClick={() => setShowAttendance(!showAttendance)}>
            {showAttendance ? "Hide attendance" : "Show attendance"}
          </button>
          {showAttendance && <PracticeAttendance practice={practice} cacheScope={cacheScope} />}
          <div>
            <button type="button" disabled={isCancelling} onClick={() => cancel(false)}>Cancel this practice</button>
            <button type="button" disabled={isCancelling} onClick={() => cancel(true)}>Cancel this and later practices</button>
            {cancelError && <div role="alert">Could not cancel practice. Please try again.</div>}
          </div>
          <form onSubmit={invite}>
            <label>
              Invite a guest by email
              <input type="email" required value={email} onChange={(event) => setEmail(event.target.value)} />
            </label>
            <button type="submit" disabled={isInviting}>Add guest</button>
            {inviteStatus === "success" && <div role="status">Guest added to this practice.</div>}
            {inviteStatus === "error" && <div role="alert">Could not add guest. Check the email and try again.</div>}
          </form>
        </>
      )}
    </article>
  );
};

const PracticeList: React.FC<PracticeListProps> = ({ practices, cacheScope }) => {
  if (practices.length === 0) return null;

  return (
    <section className="practice-list" aria-label="Practices">
      <h2>Practices</h2>
      {practices.map((practice) => <PracticeItem key={`${cacheScope}-${practice.id}`} practice={practice} cacheScope={cacheScope} />)}
    </section>
  );
};

export default PracticeList;
