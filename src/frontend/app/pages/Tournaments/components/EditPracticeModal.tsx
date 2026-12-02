import React, { useState } from "react";
import { Dialog, DialogPanel, DialogTitle } from "@headlessui/react";
import { DateTime } from "luxon";
import { faCalendarAlt, faTimes } from "@fortawesome/free-solid-svg-icons";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { PracticeViewModel, useUpdatePracticeMutation } from "../../../store/teamPracticesApi";
import { toTimeOnlyString } from "../../../utils/dateUtils";

interface EditPracticeModalProps {
  practice: PracticeViewModel;
  onClose: () => void;
}

const EditPracticeModal: React.FC<EditPracticeModalProps> = ({ practice, onClose }) => {
  const [updatePractice, { isLoading }] = useUpdatePracticeMutation();
  const start = DateTime.fromISO(practice.startsAt, { setZone: true }).setZone(practice.timeZone);
  const end = DateTime.fromISO(practice.endsAt, { setZone: true }).setZone(practice.timeZone);
  const [name, setName] = useState(practice.name);
  const [description, setDescription] = useState(practice.description || "");
  const [location, setLocation] = useState(practice.location || "");
  const [date, setDate] = useState(start.toISODate() || "");
  const [time, setTime] = useState(start.isValid ? start.toFormat(start.second === 0 ? "HH:mm" : "HH:mm:ss") : "");
  const [duration, setDuration] = useState(start.isValid && end.isValid ? end.diff(start, "minutes").minutes : 0);
  const [timeZone, setTimeZone] = useState(practice.timeZone);
  const [scope, setScope] = useState<"single" | "future" | "all">("single");
  const [error, setError] = useState("");
  const scopes = [
    { value: "single", label: "Only this practice", help: "Other practices stay unchanged." },
    { value: "future", label: "This and future practices", help: "Apply to this practice and later occurrences in its series." },
    { value: "all", label: "All practices in this series", help: "Includes earlier dates, even past practices. Cancelled practices stay unchanged." },
  ] as const;

  const close = () => {
    if (!isLoading) onClose();
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError("");
    try {
      await updatePractice({
        teamId: practice.teamId,
        practiceId: practice.id,
        updateTeamPracticeRequest: {
          name, description: description || null, location: location || null, date, time: toTimeOnlyString(time),
          durationMinutes: duration, timeZone, includeFuture: scope === "future", includeAll: scope === "all",
        },
      }).unwrap();
      onClose();
    } catch {
      setError("Could not update the practice. Check the details and try again.");
    }
  };

  return (
    <Dialog open as="div" className="relative z-50" onClose={close}>
      <div className="fixed inset-0 bg-smoke" aria-hidden="true" />
      <div className="practice-schedule-overlay">
        <DialogPanel className="practice-schedule-modal">
          <header className="practice-schedule-header">
            <div className="practice-schedule-icon" aria-hidden="true">
              <FontAwesomeIcon icon={faCalendarAlt} />
            </div>
            <div>
              <DialogTitle as="h3">Edit practice</DialogTitle>
              <p>{practice.teamName} · Update the details and choose which practices to change.</p>
            </div>
            <button type="button" className="practice-schedule-close" onClick={close}
              disabled={isLoading} aria-label="Close editing form">
              <FontAwesomeIcon icon={faTimes} />
            </button>
          </header>
          <form onSubmit={submit}>
            <div className="practice-schedule-body">
              <fieldset className="practice-schedule-section" disabled={isLoading}>
                <legend>Practice details</legend>
                <div className="practice-schedule-fields">
                  <label>Practice name
                    <input className="form-input" placeholder="e.g. Sunday team training" value={name}
                      onChange={(e) => setName(e.target.value)} maxLength={200} required />
                  </label>
                  <label>Location <span className="practice-schedule-optional">(optional)</span>
                    <input className="form-input" placeholder="e.g. Riverside Park, north field" value={location}
                      onChange={(e) => setLocation(e.target.value)} maxLength={500} />
                  </label>
                  <label className="practice-schedule-wide">Description <span className="practice-schedule-optional">(optional)</span>
                    <textarea className="form-input" rows={3} placeholder="What should players know?" value={description}
                      onChange={(e) => setDescription(e.target.value)} />
                  </label>
                </div>
              </fieldset>
              <fieldset className="practice-schedule-section" disabled={isLoading}>
                <legend>Date &amp; time</legend>
                <div className="practice-schedule-fields">
                  <label>Date
                    <input className="form-input" type="date" lang={navigator.language} value={date}
                      onChange={(e) => setDate(e.target.value)} required />
                  </label>
                  <label htmlFor="edit-practice-start-time">Start time
                    <input id="edit-practice-start-time" className="form-input" type="text" placeholder="HH:mm"
                      pattern="([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?" maxLength={8}
                      aria-describedby="edit-practice-time-format-help" value={time} onChange={(e) => setTime(e.target.value)} required />
                  </label>
                  <label>Duration (minutes)
                    <input className="form-input" type="number" min={1} step={1} value={duration}
                      onChange={(e) => setDuration(Number(e.target.value))} required />
                  </label>
                  <label>Time zone
                    <input className="form-input" aria-describedby="edit-practice-time-zone-help" value={timeZone}
                      onChange={(e) => setTimeZone(e.target.value)} maxLength={100} required />
                  </label>
                </div>
                <p id="edit-practice-time-format-help" className="practice-schedule-help">
                  Use 24-hour time, for example 14:30. Dates use your browser&apos;s regional format.
                </p>
                <p id="edit-practice-time-zone-help" className="practice-schedule-help">
                  All dates and times use this time zone. Use a region/city, such as Europe/Madrid.
                </p>
              </fieldset>
              <fieldset className="practice-schedule-section practice-schedule-repeat" disabled={isLoading}>
                <legend>Which practices should change?</legend>
                {scopes.map(({ value, label, help }) => (
                  <label key={value} className={`practice-edit-scope-option${scope === value ? " practice-edit-scope-selected" : ""}`}>
                    <input className="form-radio" type="radio" name="practice-edit-scope" value={value}
                      aria-label={label} checked={scope === value} onChange={() => setScope(value)} />
                    <span><strong>{label}</strong><span className="practice-edit-scope-help">{help}</span></span>
                  </label>
                ))}
                <p className="practice-schedule-help">
                  For a series edit, the date above belongs to this selected practice. Other dates move
                  by the same number of days, keeping the gaps between occurrences.
                </p>
              </fieldset>
              {(!start.isValid || !end.isValid) && <div role="alert">Practice time or time zone is invalid. Enter corrected details.</div>}
              {error && <div role="alert" className="error-message">{error}</div>}
            </div>
            <footer className="practice-schedule-footer">
              <p>{scopes.find((option) => option.value === scope)?.label}</p>
              <div className="practice-schedule-actions">
                <button type="button" className="btn" onClick={close} disabled={isLoading}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={isLoading}>{isLoading ? "Saving..." : "Save changes"}</button>
              </div>
            </footer>
          </form>
        </DialogPanel>
      </div>
    </Dialog>
  );
};

export default EditPracticeModal;
