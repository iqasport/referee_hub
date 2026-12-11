import React, { useId } from "react";
import { Dialog, DialogPanel, DialogTitle } from "@headlessui/react";
import { faCalendarAlt, faTimes } from "@fortawesome/free-solid-svg-icons";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";

interface PracticeFormDialogProps {
  open: boolean;
  onClose: () => void;
  onSubmit: React.FormEventHandler;
  isLoading: boolean;
  title: string;
  subtitle: string;
  closeLabel: string;
  summary: string | undefined;
  submitLabel: string;
  children: React.ReactNode;
}

export const PracticeFormDialog: React.FC<PracticeFormDialogProps> = ({
  open, onClose, onSubmit, isLoading, title, subtitle, closeLabel, summary, submitLabel, children,
}) => {
  const close = () => {
    if (!isLoading) onClose();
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
              <DialogTitle as="h3">{title}</DialogTitle>
              <p>{subtitle}</p>
            </div>
            <button type="button" className="practice-schedule-close" onClick={close}
              disabled={isLoading} aria-label={closeLabel}>
              <FontAwesomeIcon icon={faTimes} />
            </button>
          </header>
          <form onSubmit={onSubmit}>
            <div className="practice-schedule-body">{children}</div>
            <footer className="practice-schedule-footer">
              <p>{summary}</p>
              <div className="practice-schedule-actions">
                <button type="button" className="btn" onClick={close} disabled={isLoading}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={isLoading}>
                  {isLoading ? "Saving..." : submitLabel}
                </button>
              </div>
            </footer>
          </form>
        </DialogPanel>
      </div>
    </Dialog>
  );
};

export interface PracticeSchedule {
  date: string;
  time: string;
  duration: number;
  timeZone: string;
}

interface PracticeDateTimeFieldsProps {
  values: PracticeSchedule;
  onChange: (changes: Partial<PracticeSchedule>) => void;
  allowSeconds?: boolean;
  disabled?: boolean;
}

export const PracticeDateTimeFields: React.FC<PracticeDateTimeFieldsProps> = ({
  values, onChange, allowSeconds = false, disabled = false,
}) => {
  const id = useId();

  return (
    <fieldset className="practice-schedule-section" disabled={disabled}>
      <legend>Date &amp; time</legend>
      <div className="practice-schedule-fields">
        <label>Date
          <input className="form-input" type="date" lang={navigator.language} value={values.date}
            onChange={(e) => onChange({ date: e.target.value })} required />
        </label>
        <label>Start time
          <input className="form-input" type="text" placeholder="HH:mm"
            pattern={allowSeconds ? "([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?" : "([01][0-9]|2[0-3]):[0-5][0-9]"}
            maxLength={allowSeconds ? 8 : 5} aria-describedby={`${id}-time-format-help`}
            value={values.time} onChange={(e) => onChange({ time: e.target.value })} required />
        </label>
        <label>Duration (minutes)
          <input className="form-input" type="number" min={1} step={1} value={values.duration}
            onChange={(e) => onChange({ duration: Number(e.target.value) })} required />
        </label>
        <label>Time zone
          <input className="form-input" aria-describedby={`${id}-time-zone-help`} value={values.timeZone}
            onChange={(e) => onChange({ timeZone: e.target.value })} maxLength={100} required />
        </label>
      </div>
      <p id={`${id}-time-format-help`} className="practice-schedule-help">
        Use 24-hour time, for example 14:30. Dates use your browser&apos;s regional format.
      </p>
      <p id={`${id}-time-zone-help`} className="practice-schedule-help">
        All dates and times use this time zone. Use a region/city, such as Europe/Madrid.
      </p>
    </fieldset>
  );
};
