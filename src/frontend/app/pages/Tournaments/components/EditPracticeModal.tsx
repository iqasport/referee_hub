import React, { useState } from "react";
import { Dialog, DialogPanel, DialogTitle } from "@headlessui/react";
import { DateTime } from "luxon";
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
  const [time, setTime] = useState(start.isValid ? start.toFormat("HH:mm:ss") : "");
  const [duration, setDuration] = useState(start.isValid && end.isValid ? end.diff(start, "minutes").minutes : 0);
  const [timeZone, setTimeZone] = useState(practice.timeZone);
  const [includeFuture, setIncludeFuture] = useState(false);
  const [error, setError] = useState("");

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
          durationMinutes: duration, timeZone, includeFuture,
        },
      }).unwrap();
      onClose();
    } catch {
      setError("Could not update the practice. Check the details and try again.");
    }
  };

  return (
    <Dialog open as="div" className="relative z-50" onClose={close}>
      <div className="fixed inset-0 bg-black/30" aria-hidden="true" />
      <div className="fixed inset-0 flex items-center justify-center p-4 overflow-y-auto">
        <DialogPanel className="w-full max-w-xl rounded-xl bg-white p-6 shadow-xl my-8 max-h-full overflow-y-auto">
          <DialogTitle as="h3" className="text-xl font-semibold mb-4">Edit practice</DialogTitle>
          <form onSubmit={submit} className="space-y-4">
            <label className="block">Practice name
              <input className="block w-full" value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
            </label>
            <label className="block">Description
              <textarea className="block w-full" value={description} onChange={(e) => setDescription(e.target.value)} />
            </label>
            <label className="block">Location
              <input className="block w-full" value={location} onChange={(e) => setLocation(e.target.value)} maxLength={500} />
            </label>
            <label className="block">Date
              <input className="block w-full" type="date" lang={navigator.language} value={date} onChange={(e) => setDate(e.target.value)} required />
            </label>
            <label className="block" htmlFor="edit-practice-start-time">Start time
              <input id="edit-practice-start-time" className="form-input block w-full" type="text" placeholder="HH:mm"
                pattern="([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?" maxLength={8}
                aria-describedby="edit-practice-time-format-help" value={time} onChange={(e) => setTime(e.target.value)} required />
            </label>
            <p id="edit-practice-time-format-help" className="text-sm text-gray-700">Use 24-hour time, for example 14:30. Dates use your browser&apos;s regional format.</p>
            <label className="block">Duration (minutes)
              <input className="block w-full" type="number" min={1} step={1} value={duration} onChange={(e) => setDuration(Number(e.target.value))} required />
            </label>
            <label className="block">Time zone (IANA)
              <input className="block w-full" value={timeZone} onChange={(e) => setTimeZone(e.target.value)} maxLength={100} required />
            </label>
            <label className="block">
              <input type="checkbox" checked={includeFuture} onChange={(e) => setIncludeFuture(e.target.checked)} />
              Apply to this and later practices in the series
            </label>
            {(!start.isValid || !end.isValid) && <div role="alert">Practice time or time zone is invalid. Enter corrected details.</div>}
            {error && <div role="alert" className="text-red-700">{error}</div>}
            <div className="flex justify-end gap-2">
              <button type="button" className="btn" onClick={close} disabled={isLoading}>Cancel</button>
              <button type="submit" className="btn btn-primary" disabled={isLoading}>{isLoading ? "Saving..." : "Save changes"}</button>
            </div>
          </form>
        </DialogPanel>
      </div>
    </Dialog>
  );
};

export default EditPracticeModal;
