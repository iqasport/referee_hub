import React, { useState } from "react";
import { Dialog, DialogPanel, DialogTitle } from "@headlessui/react";
import { faCalendarAlt, faTimes } from "@fortawesome/free-solid-svg-icons";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { ManagedTeamViewModel } from "../../../store/serviceApi";
import { useCreatePracticesMutation } from "../../../store/teamPracticesApi";
import { toTimeOnlyString } from "../../../utils/dateUtils";

interface AddPracticeModalProps {
  open: boolean;
  onClose: () => void;
  teams: ManagedTeamViewModel[];
}

const AddPracticeModal: React.FC<AddPracticeModalProps> = ({ open, onClose, teams }) => {
  const [createPractices, { isLoading }] = useCreatePracticesMutation();
  const [teamId, setTeamId] = useState("");
  const [name, setName] = useState("");
  const [location, setLocation] = useState("");
  const [date, setDate] = useState("");
  const [time, setTime] = useState("");
  const [duration, setDuration] = useState(90);
  const [timeZone, setTimeZone] = useState(
    Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC"
  );
  const [repeat, setRepeat] = useState(false);
  const [repeatUntil, setRepeatUntil] = useState("");
  const [error, setError] = useState("");
  const locale = navigator.language;

  const close = () => {
    if (!isLoading) onClose();
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError("");
    try {
      await createPractices({
        teamId,
        createTeamPracticeRequest: {
          name,
          location: location || undefined,
          date,
          time: toTimeOnlyString(time),
          durationMinutes: duration,
          timeZone,
          repeatUntil: repeat ? repeatUntil : undefined,
        },
      }).unwrap();
      setName("");
      setLocation("");
      setDate("");
      setTime("");
      setRepeat(false);
      setRepeatUntil("");
      onClose();
    } catch {
      setError("Could not schedule the practice. Check the details and try again.");
    }
  };

  return (
    <Dialog open={open} as="div" className="relative z-50" onClose={close}>
      <div className="fixed inset-0 bg-smoke" aria-hidden="true" />
      <div className="practice-schedule-overlay">
        <DialogPanel className="practice-schedule-modal">
          <header className="practice-schedule-header">
            <div className="practice-schedule-icon" aria-hidden="true">
              <FontAwesomeIcon icon={faCalendarAlt} />
            </div>
            <div>
              <DialogTitle as="h3">Schedule practice</DialogTitle>
              <p>Create a single practice or a weekly series for your team.</p>
            </div>
            <button
              type="button"
              className="practice-schedule-close"
              onClick={close}
              disabled={isLoading}
              aria-label="Close scheduling form"
            >
              <FontAwesomeIcon icon={faTimes} />
            </button>
          </header>
          <form onSubmit={submit}>
            <div className="practice-schedule-body">
              <fieldset className="practice-schedule-section">
                <legend>Practice details</legend>
                <div className="practice-schedule-fields">
                  <label>
                    Team
                    <select
                      className="form-select"
                      value={teamId}
                      onChange={(e) => setTeamId(e.target.value)}
                      required
                    >
                      <option value="">Select a team</option>
                      {teams.map((team) => (
                        <option key={team.teamId} value={team.teamId} disabled={!team.teamId}>
                          {team.teamName || "Unavailable team"}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    Practice name
                    <input
                      className="form-input"
                      placeholder="e.g. Sunday team training"
                      value={name}
                      onChange={(e) => setName(e.target.value)}
                      maxLength={200}
                      required
                    />
                  </label>
                  <label className="practice-schedule-wide" htmlFor="practice-location">
                    Location <span className="practice-schedule-optional">(optional)</span>
                    <input
                      id="practice-location"
                      className="form-input"
                      placeholder="e.g. Riverside Park, north field"
                      value={location}
                      onChange={(e) => setLocation(e.target.value)}
                      maxLength={500}
                    />
                  </label>
                </div>
              </fieldset>
              <fieldset className="practice-schedule-section">
                <legend>Date &amp; time</legend>
                <div className="practice-schedule-fields">
                  <label>
                    Date
                    <input
                      className="form-input"
                      type="date"
                      lang={locale}
                      value={date}
                      onChange={(e) => setDate(e.target.value)}
                      required
                    />
                  </label>
                  <label htmlFor="practice-start-time">
                    Start time
                    <input
                      id="practice-start-time"
                      className="form-input"
                      type="text"
                      placeholder="HH:mm"
                      pattern="([01][0-9]|2[0-3]):[0-5][0-9]"
                      maxLength={5}
                      aria-describedby="practice-time-format-help"
                      value={time}
                      onChange={(e) => setTime(e.target.value)}
                      required
                    />
                  </label>
                  <label>
                    Duration (minutes)
                    <input
                      className="form-input"
                      type="number"
                      min={1}
                      step={1}
                      value={duration}
                      onChange={(e) => setDuration(Number(e.target.value))}
                      required
                    />
                  </label>
                  <label htmlFor="practice-time-zone">
                    Time zone
                    <input
                      id="practice-time-zone"
                      className="form-input"
                      aria-describedby="practice-time-zone-help"
                      value={timeZone}
                      onChange={(e) => setTimeZone(e.target.value)}
                      maxLength={100}
                      required
                    />
                  </label>
                </div>
                <p id="practice-time-format-help" className="practice-schedule-help">
                  Use 24-hour time, for example 14:30. Dates use your browser&apos;s regional format.
                </p>
                <p id="practice-time-zone-help" className="practice-schedule-help">
                  All dates and times use this time zone. Use a region/city, such as Europe/Madrid.
                </p>
              </fieldset>
              <fieldset className="practice-schedule-section practice-schedule-repeat">
                <legend>Repeats</legend>
                <label className="practice-schedule-repeat-toggle" htmlFor="practice-repeat">
                  <input
                    id="practice-repeat"
                    className="form-checkbox"
                    type="checkbox"
                    checked={repeat}
                    onChange={(e) => setRepeat(e.target.checked)}
                    aria-describedby="practice-repeat-help"
                  />
                  Repeat weekly
                </label>
                <p id="practice-repeat-help" className="practice-schedule-help">
                  {repeat
                    ? "Repeats every week at the same local time, including when the clocks change."
                    : "Leave off to schedule just one practice."}
                </p>
                {repeat && (
                  <div className="practice-schedule-repeat-end">
                    <label htmlFor="practice-repeat-until">
                      Repeat until
                      <input
                        id="practice-repeat-until"
                        className="form-input"
                        aria-describedby="practice-repeat-limit"
                        type="date"
                        lang={locale}
                        min={date}
                        value={repeatUntil}
                        onChange={(e) => setRepeatUntil(e.target.value)}
                        required
                      />
                    </label>
                    <p id="practice-repeat-limit" className="practice-schedule-help">
                      The last practice is on or before this date. Up to 52 practices, including the
                      first.
                    </p>
                  </div>
                )}
              </fieldset>
              {error && (
                <div role="alert" className="error-message">
                  {error}
                </div>
              )}
            </div>
            <footer className="practice-schedule-footer">
              <p>{repeat ? "Schedule a weekly series" : "Schedule one practice"}</p>
              <div className="practice-schedule-actions">
                <button type="button" className="btn" onClick={close} disabled={isLoading}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={isLoading}>
                  {isLoading ? "Saving..." : "Schedule"}
                </button>
              </div>
            </footer>
          </form>
        </DialogPanel>
      </div>
    </Dialog>
  );
};

export default AddPracticeModal;
