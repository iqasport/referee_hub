import React, { useState } from "react";
import { DateTime } from "luxon";
import { faBell, faChevronDown, faMapMarkerAlt } from "@fortawesome/free-solid-svg-icons";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import EditPracticeModal from "./EditPracticeModal";
import PracticeReminderForm from "./PracticeReminderForm";
import PracticeInviteLink from "./PracticeInviteLink";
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

const PracticeAttendance: React.FC<{ practice: PracticeViewModel; cacheScope: string }> = ({
  practice,
  cacheScope,
}) => {
  const args = { teamId: practice.teamId, practiceId: practice.id, cacheScope };
  const { currentData, isFetching, isError } = useGetPracticeAttendanceQuery(args, {
    refetchOnMountOrArgChange: true,
  });
  if (isFetching) return <div role="status">Loading attendance...</div>;
  if (isError) return <div role="alert">Could not load attendance.</div>;
  if (!currentData) return null;
  if (currentData.length === 0) return <p>No participants yet.</p>;

  const groups: { response: PracticeResponse | null; label: string }[] = [
    { response: "Yes", label: "Yes" },
    { response: "Maybe", label: "Maybe" },
    { response: "No", label: "No" },
    { response: null, label: "Not answered" },
  ];
  return (
    <div className="practice-attendance-groups">
      {groups.map(({ response, label }) => {
        const attendees = currentData.filter((attendee) => (attendee.response ?? null) === response);
        if (attendees.length === 0) return null;
        return (
          <section key={label} aria-label={label}>
            <h4>{label} ({attendees.length})</h4>
            <ul aria-label={`${label} for ${practice.name}`}>
              {attendees.map((attendee) => (
                <li key={attendee.userId}>
                  {[attendee.firstName, attendee.lastName].filter(Boolean).join(" ") || "Unnamed attendee"}
                  {attendee.isGuest && <span className="practice-list-label">Guest</span>}
                </li>
              ))}
            </ul>
          </section>
        );
      })}
    </div>
  );
};

const PracticeTime: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const start = DateTime.fromISO(practice.startsAt, { setZone: true }).setZone(practice.timeZone);
  const end = DateTime.fromISO(practice.endsAt, { setZone: true }).setZone(practice.timeZone);

  return (
    <div className="practice-item-time">
      {!start.isValid || !end.isValid ? (
        <div role="alert">Practice time or time zone is invalid.</div>
      ) : (
        <>
          <div>
            {start.setLocale(navigator.language).toLocaleString({
              weekday: "short",
              day: "numeric",
              month: "short",
              year: "numeric",
            })}
          </div>
          <div>
            {start.toFormat("HH:mm")} –{" "}
            {start.hasSame(end, "day")
              ? end.toFormat("HH:mm")
              : end.setLocale(navigator.language).toLocaleString(DateTime.DATE_SHORT) +
                " " +
                end.toFormat("HH:mm")}
          </div>
          <span className="practice-item-zone">{practice.timeZone}</span>
        </>
      )}
    </div>
  );
};

const PracticeLocation: React.FC<{ location?: string | null }> = ({ location }) => {
  if (!location) return null;
  return (
    <p className="practice-item-location">
      <FontAwesomeIcon icon={faMapMarkerAlt} aria-hidden="true" /> {location}
    </p>
  );
};

const PracticeAttendanceSummary: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const { goingCount, maybeCount, notGoingCount } = practice;
  if (!(goingCount > 0 || maybeCount > 0 || notGoingCount > 0)) return null;
  return (
    <div className="practice-attendance-summary" aria-label={`Attendance summary for ${practice.name}`}>
      {goingCount > 0 && <span className="practice-attendance-going">{goingCount} going</span>}
      {maybeCount > 0 && <span>{maybeCount} maybe</span>}
      {notGoingCount > 0 && <span>{notGoingCount} not going</span>}
    </div>
  );
};

const PracticeAttendanceSection: React.FC<{ practice: PracticeViewModel; cacheScope: string }> = ({
  practice,
  cacheScope,
}) => {
  const [showAttendance, setShowAttendance] = useState(false);
  if (practice.isGuest) return null;
  return (
    <>
      <button
        className="practice-action practice-attendance-toggle"
        type="button"
        aria-expanded={showAttendance}
        aria-controls={`practice-attendance-${practice.id}`}
        onClick={() => setShowAttendance(!showAttendance)}
      >
        {showAttendance ? "Hide attendance details" : "Attendance details"}
        {" "}<FontAwesomeIcon icon={faChevronDown} aria-hidden="true" />
      </button>
      {showAttendance && (
        <div id={`practice-attendance-${practice.id}`} className="practice-item-panel practice-attendance-panel">
          <h4>Who is attending?</h4>
          <PracticeAttendance practice={practice} cacheScope={cacheScope} />
        </div>
      )}
    </>
  );
};

const PracticeResponseActions: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const [updateResponse, { isLoading: isResponding }] = useUpdatePracticeResponseMutation();
  const [responseError, setResponseError] = useState(false);

  const respond = async (response: PracticeResponse) => {
    setResponseError(false);
    try {
      await updateResponse({
        practiceId: practice.id,
        updatePracticeResponseRequest: { response },
      }).unwrap();
    } catch {
      setResponseError(true);
    }
  };

  return (
    <>
      <div className="practice-response" role="group" aria-label={`Response to ${practice.name}`}>
        <span>Going?</span>
        <div className="practice-response-buttons">
          {(["Yes", "No", "Maybe"] as PracticeResponse[]).map((response) => (
            <button
              className="practice-action"
              key={response}
              type="button"
              disabled={isResponding}
              aria-pressed={practice.response === response}
              data-response={response}
              onClick={() => respond(response)}
            >
              {response}
            </button>
          ))}
        </div>
      </div>
      {responseError && (
        <div role="alert" className="practice-item-error">
          Could not save your response. Please try again.
        </div>
      )}
    </>
  );
};

const PracticeReminder: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const [showReminder, setShowReminder] = useState(false);
  return (
    <>
      <button
        className="practice-action"
        type="button"
        aria-expanded={showReminder}
        aria-controls={`practice-reminder-${practice.id}`}
        onClick={() => setShowReminder(!showReminder)}
      >
        <FontAwesomeIcon icon={faBell} aria-hidden="true" />{" "}
        {showReminder ? "Hide reminder" : "Set reminder"}
      </button>
      {showReminder && (
        <div id={`practice-reminder-${practice.id}`} className="practice-item-panel">
          <PracticeReminderForm practice={practice} />
        </div>
      )}
    </>
  );
};

interface PracticeManagementPanelProps {
  practice: PracticeViewModel;
  editing: boolean;
  onEdit: () => void;
  onCloseEdit: () => void;
  email: string;
  onEmailChange: (email: string) => void;
  onInvite: (event: React.FormEvent) => void;
  isInviting: boolean;
  inviteStatus: "success" | "error" | null;
  onCancel: (includeFuture: boolean) => void;
  isCancelling: boolean;
  cancelError: boolean;
}

const PracticeManagementPanel: React.FC<PracticeManagementPanelProps> = ({
  practice,
  editing,
  onEdit,
  onCloseEdit,
  email,
  onEmailChange,
  onInvite,
  isInviting,
  inviteStatus,
  onCancel,
  isCancelling,
  cancelError,
}) => (
  <>
    <h4>Manage this practice</h4>
    <div className="practice-management-actions">
      <button className="practice-action" type="button" onClick={onEdit}>
        Edit practice
      </button>
      {editing && <EditPracticeModal practice={practice} onClose={onCloseEdit} />}
    </div>
    <PracticeInviteLink practice={practice} />
    <form className="practice-guest-form" onSubmit={onInvite}>
      <label>
        Invite a guest by email
        <input
          className="form-input"
          type="email"
          placeholder="player@example.com"
          required
          value={email}
          onChange={(event) => onEmailChange(event.target.value)}
        />
      </label>
      <button className="practice-action" type="submit" disabled={isInviting}>
        {isInviting ? "Adding..." : "Add guest"}
      </button>
      <p className="practice-item-help">
        Guests need a Hub account. This invitation applies only to this practice.
      </p>
      {inviteStatus === "success" && <div role="status">Guest added to this practice.</div>}
      {inviteStatus === "error" && (
        <div role="alert">Could not add guest. Check the email and try again.</div>
      )}
    </form>
    <div className="practice-cancel-actions">
      <button
        className="practice-action practice-action-danger"
        type="button"
        disabled={isCancelling}
        onClick={() => onCancel(false)}
      >
        Cancel this practice
      </button>
      <button
        className="practice-action practice-action-danger"
        type="button"
        disabled={isCancelling}
        onClick={() => onCancel(true)}
      >
        Cancel this and later practices
      </button>
    </div>
    {cancelError && (
      <div role="alert" className="practice-item-error">
        Could not cancel practice. Please try again.
      </div>
    )}
  </>
);

const PracticeManagement: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const [inviteGuest, { isLoading: isInviting }] = useInvitePracticeGuestMutation();
  const [cancelPractice, { isLoading: isCancelling }] = useCancelPracticeMutation();
  const [email, setEmail] = useState("");
  const [inviteStatus, setInviteStatus] = useState<"success" | "error" | null>(null);
  const [editing, setEditing] = useState(false);
  const [cancelError, setCancelError] = useState(false);
  const [showManagement, setShowManagement] = useState(false);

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
      await cancelPractice({
        teamId: practice.teamId,
        practiceId: practice.id,
        includeFuture,
      }).unwrap();
    } catch {
      setCancelError(true);
    }
  };

  if (!practice.isManager) return null;
  return (
    <>
      <button
        className="practice-action"
        type="button"
        aria-expanded={showManagement}
        aria-controls={`practice-management-${practice.id}`}
        onClick={() => setShowManagement(!showManagement)}
      >
        Manage practice <FontAwesomeIcon icon={faChevronDown} aria-hidden="true" />
      </button>
      {showManagement && (
        <div id={`practice-management-${practice.id}`} className="practice-item-panel">
          <PracticeManagementPanel
            practice={practice}
            editing={editing}
            onEdit={() => setEditing(true)}
            onCloseEdit={() => setEditing(false)}
            email={email}
            onEmailChange={setEmail}
            onInvite={invite}
            isInviting={isInviting}
            inviteStatus={inviteStatus}
            onCancel={cancel}
            isCancelling={isCancelling}
            cancelError={cancelError}
          />
        </div>
      )}
    </>
  );
};

const PracticeItem: React.FC<{ practice: PracticeViewModel; cacheScope: string }> = ({
  practice,
  cacheScope,
}) => (
  <article className="practice-list-item">
    <header className="practice-item-header">
      <div>
        <span className="practice-list-label">Practice{practice.isGuest && " · Guest"}</span>
        <h3>{practice.name}</h3>
        <p className="practice-item-team">{practice.teamName}</p>
      </div>
      <PracticeTime practice={practice} />
    </header>
    <PracticeLocation location={practice.location} />
    <PracticeAttendanceSummary practice={practice} />
    <PracticeAttendanceSection practice={practice} cacheScope={cacheScope} />
    <div className="practice-item-actions">
      <PracticeResponseActions practice={practice} />
      <div className="practice-secondary-actions">
        <PracticeReminder practice={practice} />
        <PracticeManagement practice={practice} />
      </div>
    </div>
  </article>
  );

const PracticeList: React.FC<PracticeListProps> = ({ practices, cacheScope }) => {
  const [page, setPage] = useState(1);
  if (practices.length === 0) return null;
  const pageSize = 5;
  const pageCount = Math.ceil(practices.length / pageSize);
  const currentPage = Math.min(page, pageCount);
  const firstIndex = (currentPage - 1) * pageSize;
  const visiblePractices = practices.slice(firstIndex, firstIndex + pageSize);

  return (
    <section className="practice-list" aria-label="Practices">
      <div className="practice-list-heading">
        <h2>
          Practices <span className="practice-list-count">{practices.length}</span>
        </h2>
        <p>Five per page. Use Calendar view to see the full schedule.</p>
      </div>
      <div className="practice-card-grid">
        {visiblePractices.map((practice) => (
          <PracticeItem
            key={`${cacheScope}-${practice.id}`}
            practice={practice}
            cacheScope={cacheScope}
          />
        ))}
      </div>
      {pageCount > 1 && (
        <nav className="practice-pagination" aria-label="Practice pages">
          <p role="status">
            Showing {firstIndex + 1}–{Math.min(firstIndex + pageSize, practices.length)} of{" "}
            {practices.length} practices
          </p>
          <div className="practice-pagination-actions">
            <button
              className="practice-action"
              type="button"
              disabled={currentPage === 1}
              onClick={() => setPage(currentPage - 1)}
            >
              Previous
            </button>
            <span>
              Page {currentPage} of {pageCount}
            </span>
            <button
              className="practice-action"
              type="button"
              disabled={currentPage === pageCount}
              onClick={() => setPage(currentPage + 1)}
            >
              Next
            </button>
          </div>
        </nav>
      )}
    </section>
  );
};

export default PracticeList;
