import React, { useState } from "react";
import { Dialog, DialogPanel, DialogTitle } from "@headlessui/react";
import { ManagedTeamViewModel } from "../../../store/serviceApi";
import { useCreatePracticesMutation } from "../../../store/teamPracticesApi";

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
  const [timeZone, setTimeZone] = useState(Intl.DateTimeFormat().resolvedOptions().timeZone || "UTC");
  const [repeat, setRepeat] = useState(false);
  const [repeatUntil, setRepeatUntil] = useState("");
  const [error, setError] = useState("");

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
          time,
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
      <div className="fixed inset-0 bg-black/30" aria-hidden="true" />
      <div className="fixed inset-0 flex items-center justify-center p-4 overflow-y-auto">
        <DialogPanel className="w-full max-w-xl rounded-xl bg-white p-6 shadow-xl my-8 max-h-full overflow-y-auto">
          <DialogTitle as="h3" className="text-xl font-semibold mb-4">Schedule practice</DialogTitle>
          <form onSubmit={submit} className="space-y-4">
            <label className="block">Team
              <select className="block w-full" value={teamId} onChange={(e) => setTeamId(e.target.value)} required>
                <option value="">Select a team</option>
                {teams.map((team) => (
                  <option key={team.teamId} value={team.teamId} disabled={!team.teamId}>
                    {team.teamName || "Unavailable team"}
                  </option>
                ))}
              </select>
            </label>
            <label className="block">Practice name
              <input className="block w-full" value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
            </label>
            <label className="block">Location
              <input className="block w-full" value={location} onChange={(e) => setLocation(e.target.value)} maxLength={500} />
            </label>
            <label className="block">Date
              <input className="block w-full" type="date" value={date} onChange={(e) => setDate(e.target.value)} required />
            </label>
            <label className="block">Start time
              <input className="block w-full" type="time" value={time} onChange={(e) => setTime(e.target.value)} required />
            </label>
            <label className="block">Duration (minutes)
              <input className="block w-full" type="number" min={1} step={1} value={duration} onChange={(e) => setDuration(Number(e.target.value))} required />
            </label>
            <label className="block">Time zone (IANA)
              <input className="block w-full" value={timeZone} onChange={(e) => setTimeZone(e.target.value)} maxLength={100} required />
            </label>
            <label className="block">
              <input type="checkbox" checked={repeat} onChange={(e) => setRepeat(e.target.checked)} /> Repeat weekly
            </label>
            {repeat && (
              <label className="block">Repeat until
                <input className="block w-full" type="date" min={date} value={repeatUntil} onChange={(e) => setRepeatUntil(e.target.value)} required />
                <span className="block text-sm">Up to 52 practices, including the first.</span>
              </label>
            )}
            {error && <div role="alert" className="text-red-700">{error}</div>}
            <div className="flex justify-end gap-2">
              <button type="button" className="btn" onClick={close} disabled={isLoading}>Cancel</button>
              <button type="submit" className="btn btn-primary" disabled={isLoading}>{isLoading ? "Saving..." : "Schedule"}</button>
            </div>
          </form>
        </DialogPanel>
      </div>
    </Dialog>
  );
};

export default AddPracticeModal;
