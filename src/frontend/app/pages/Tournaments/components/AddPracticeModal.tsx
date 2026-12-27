import React, { useState } from "react";
import { ManagedTeamViewModel } from "../../../store/serviceApi";
import { useCreatePracticesMutation } from "../../../store/teamPracticesApi";
import { toTimeOnlyString } from "../../../utils/dateUtils";
import { PracticeDateTimeFields, PracticeFormDialog, PracticeSchedule } from "./PracticeForm";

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
  const [schedule, setSchedule] = useState<PracticeSchedule>(() => ({
    date: "",
    time: "",
    duration: 90,
    timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC",
  }));
  const { date, time, duration, timeZone } = schedule;
  const [repeat, setRepeat] = useState(false);
  const [repeatUntil, setRepeatUntil] = useState("");
  const [error, setError] = useState("");
  const locale = navigator.language;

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
      setSchedule((current) => ({ ...current, date: "", time: "" }));
      setRepeat(false);
      setRepeatUntil("");
      onClose();
    } catch {
      setError("Could not schedule the practice. Check the details and try again.");
    }
  };

  return (
    <PracticeFormDialog open={open} onClose={onClose} onSubmit={submit} isLoading={isLoading}
      title="Schedule practice" subtitle="Create a single practice or a weekly series for your team."
      closeLabel="Close scheduling form" summary={repeat ? "Schedule a weekly series" : "Schedule one practice"}
      submitLabel="Schedule">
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
      <PracticeDateTimeFields values={schedule}
        onChange={(changes) => setSchedule((current) => ({ ...current, ...changes }))} />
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
    </PracticeFormDialog>
  );
};

export default AddPracticeModal;
