import React, { useState } from "react";
import {
  useCreatePracticeInvitationLinkMutation,
  PracticeViewModel,
} from "../../../store/teamPracticesApi";

const PracticeInviteLink: React.FC<{ practice: PracticeViewModel }> = ({ practice }) => {
  const [createLink, { isLoading }] = useCreatePracticeInvitationLinkMutation();
  const [link, setLink] = useState("");
  const [error, setError] = useState("");
  const [copied, setCopied] = useState(false);

  const generate = async () => {
    setError("");
    setCopied(false);
    try {
      const result = await createLink({
        teamId: practice.teamId,
        practiceId: practice.id,
      }).unwrap();
      setLink(`${window.location.origin}/practice-invitation#${encodeURIComponent(result.token)}`);
    } catch {
      setError(
        "Could not create an invitation link. The practice may have started or been cancelled."
      );
    }
  };

  const copy = async () => {
    setError("");
    setCopied(false);
    try {
      await navigator.clipboard.writeText(link);
      setCopied(true);
    } catch {
      setError("Could not copy the link. Select the link below and copy it manually.");
    }
  };

  return (
    <div className="practice-invite-link">
      <h4>Invite with a link</h4>
      <p className="practice-item-help">
        Anyone with this link can join this practice after signing in or creating a Hub account. The
        link expires when the practice starts.
      </p>
      {!link ? (
        <button className="practice-action" type="button" disabled={isLoading} onClick={generate}>
          {isLoading ? "Creating..." : "Create invitation link"}
        </button>
      ) : (
        <>
          <label>
            Invitation link
            <input
              className="form-input"
              readOnly
              value={link}
              onFocus={(event) => event.target.select()}
            />
          </label>
          <button className="practice-action" type="button" onClick={copy}>
            Copy invitation link
          </button>
        </>
      )}
      {copied && <p role="status">Invitation link copied.</p>}
      {error && (
        <p role="alert" className="practice-item-error">
          {error}
        </p>
      )}
    </div>
  );
};

export default PracticeInviteLink;
