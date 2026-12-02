import React, { useState } from "react";
import { DateTime } from "luxon";
import { PracticeViewModel, useUpdatePracticeMutation } from "../../../store/teamPracticesApi";
import { toTimeOnlyString } from "../../../utils/dateUtils";
import { PracticeDateTimeFields, PracticeFormDialog, PracticeSchedule } from "./PracticeForm";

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
  const [schedule, setSchedule] = useState<PracticeSchedule>(() => ({
    date: start.toISODate() || "",
    time: start.isValid ? start.toFormat(start.second === 0 ? "HH:mm" : "HH:mm:ss") : "",
    duration: start.isValid && end.isValid ? end.diff(start, "minutes").minutes : 0,
    timeZone: practice.timeZone,
  }));
  const { date, time, duration, timeZone } = schedule;
  const [scope, setScope] = useState<"single" | "future" | "all">("single");
  const [error, setError] = useState("");
  const scopes = [
    { value: "single", label: "Only this practice", help: "Other practices stay unchanged." },
    { value: "future", label: "This and future practices", help: "Apply to this practice and later occurrences in its series." },
    { value: "all", label: "All practices in this series", help: "Includes earlier dates, even past practices. Cancelled practices stay unchanged." },
  ] as const;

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
    <PracticeFormDialog open onClose={onClose} onSubmit={submit} isLoading={isLoading}
      title="Edit practice" subtitle={`${practice.teamName} · Update the details and choose which practices to change.`}
      closeLabel="Close editing form" summary={scopes.find((option) => option.value === scope)?.label}
      submitLabel="Save changes">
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
      <PracticeDateTimeFields values={schedule} allowSeconds disabled={isLoading}
        onChange={(changes) => setSchedule((current) => ({ ...current, ...changes }))} />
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
    </PracticeFormDialog>
  );
};

export default EditPracticeModal;
