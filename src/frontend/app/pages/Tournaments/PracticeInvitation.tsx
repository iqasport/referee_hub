import React, { useState } from "react";
import { Link, useLocation } from "react-router-dom";
import { useCurrentUser } from "../../CurrentUserContext";
import { useGetPracticeQuery, useJoinPracticeMutation } from "../../store/teamPracticesApi";
import PracticeList from "./components/PracticeList";
import { applyNavigationParams } from "../../utils/navigationUtils";

const JoinedPractice: React.FC<{ practiceId: string; cacheScope: string }> = ({
  practiceId,
  cacheScope,
}) => {
  const args = { practiceId, cacheScope };
  const { currentData, isFetching, isError } = useGetPracticeQuery(args, {
    refetchOnMountOrArgChange: true,
  });
  if (isFetching) return <p role="status">Loading practice...</p>;
  if (isError) return <p role="alert">This practice is no longer available.</p>;
  return currentData ? <PracticeList practices={[currentData]} cacheScope={cacheScope} /> : null;
};

const PracticeInvitation: React.FC = () => {
  const location = useLocation();
  const { currentUser, isLoading, isRefreshing, isError, isAnonymous } = useCurrentUser();
  const [join, { isLoading: isJoining }] = useJoinPracticeMutation();
  const [accepted, setAccepted] = useState<{ practiceId: string; token: string; cacheScope: string }>();
  const [error, setError] = useState("");
  const token = location.hash.slice(1);
  const returnUrl = encodeURIComponent(`${location.pathname}${location.search}${location.hash}`);
  const cacheScope = JSON.stringify([
    currentUser?.userId || "",
    new URLSearchParams(location.search).get("impersonate") || "",
  ]);

  const accept = async () => {
    setError("");
    try {
      const practice = await join({ joinPracticeRequest: { token } }).unwrap();
      setAccepted({ practiceId: practice.id, token, cacheScope });
    } catch {
      setError(
        "Could not join this practice. The invitation may be invalid, expired or cancelled. Ask the manager for a new link, or try again."
      );
    }
  };

  if (isLoading || isRefreshing) return <p role="status">Checking your account...</p>;
  return (
    <section className="practice-invitation-page">
      <h1>Practice invitation</h1>
      {!token ? (
        <p role="alert">This invitation link is incomplete. Ask the manager for a new link.</p>
      ) : isAnonymous ? (
        <>
          <p>
            Sign in or create a Hub account to join this one practice as a guest. You will not join
            the team or gain access to its other practices.
          </p>
          <div className="practice-management-actions">
            <a className="practice-action" href={`/sign_in?returnUrl=${returnUrl}`}>
              Sign in
            </a>
            <a className="practice-action" href={`/sign_up?returnUrl=${returnUrl}`}>
              Create account
            </a>
          </div>
        </>
      ) : isError ? (
        <p role="alert">Could not check your account. Refresh the page and try again.</p>
      ) : accepted?.token === token && accepted.cacheScope === cacheScope ? (
        <>
          <p role="status">You have access to this practice. Choose your response below.</p>
          <JoinedPractice key={cacheScope} practiceId={accepted.practiceId} cacheScope={cacheScope} />
        </>
      ) : (
        <>
          <p>
            Join this practice as a guest. This does not add you to the team or its other practices.
          </p>
          <button className="practice-action" type="button" onClick={accept} disabled={isJoining}>
            {isJoining ? "Joining..." : "Join practice"}
          </button>
          {error && (
            <p role="alert" className="practice-item-error">
              {error}
            </p>
          )}
        </>
      )}
      <Link to={applyNavigationParams("/tournaments", location.search)} className="practice-action">
        Back to Events
      </Link>
    </section>
  );
};

export default PracticeInvitation;
