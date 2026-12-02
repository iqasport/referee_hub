import React, { useState } from "react";
import { PracticeViewModel, useUpdatePracticeReminderMutation } from "../../../store/teamPracticesApi";

const PracticeReminderForm: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const [updateReminder, { isLoading }] = useUpdatePracticeReminderMutation();
  const [minutes, setMinutes] = useState(practice.reminderMinutes?.toString() || "");
  const [email, setEmail] = useState(practice.remindByEmail);
  const [inApp, setInApp] = useState(practice.remindInApp);
  const [status, setStatus] = useState<"saved" | "error" | "channels" | null>(null);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setStatus(null);
    if (minutes && !email && !inApp) {
      setStatus("channels");
      return;
    }
    try {
      await updateReminder({
        practiceId: practice.id,
        updatePracticeReminderRequest: {
          reminderMinutes: minutes ? Number(minutes) : null,
          remindByEmail: Boolean(minutes) && email,
          remindInApp: Boolean(minutes) && inApp,
        },
      }).unwrap();
      setStatus("saved");
    } catch {
      setStatus("error");
    }
  };

  return (
    <form className="practice-reminder-form" onSubmit={submit}>
      <label>Remind me
        <select className="form-select" value={minutes} onChange={(event) => setMinutes(event.target.value)}>
          <option value="">No reminder</option>
          <option value="60">1 hour before</option>
          <option value="1440">24 hours before</option>
          <option value="10080">1 week before</option>
        </select>
      </label>
      {minutes && (
        <fieldset>
          <legend>Delivery</legend>
          <label><input className="form-checkbox" type="checkbox" checked={inApp} onChange={(event) => setInApp(event.target.checked)} /> In app</label>
          <label><input className="form-checkbox" type="checkbox" checked={email} onChange={(event) => setEmail(event.target.checked)} /> Email</label>
        </fieldset>
      )}
      <button className="practice-action" type="submit" disabled={isLoading}>{isLoading ? "Saving..." : "Save reminder"}</button>
      {status === "saved" && <div role="status">Reminder saved.</div>}
      {status === "channels" && <div role="alert">Choose at least one delivery method.</div>}
      {status === "error" && <div role="alert">Could not save your reminder. Please try again.</div>}
    </form>
  );
};

export default PracticeReminderForm;
