import React, { useMemo } from "react";
import { useGetParticipantsQuery } from "../../../store/serviceApi";
import { useGetPublicTournamentParticipantsQuery } from "../../../store/publicTournamentParticipantsApi";
import TeamLogo from "./TeamLogo";

interface ParticipantStatsProps {
  tournamentId: string;
  isPrivate: boolean;
}

const ParticipantStats: React.FC<ParticipantStatsProps> = ({ tournamentId, isPrivate }) => {
  const publicQuery = useGetPublicTournamentParticipantsQuery(
    { tournamentId },
    { skip: isPrivate, pollingInterval: 240000 }
  );
  const privateQuery = useGetParticipantsQuery(
    { tournamentId },
    { skip: !isPrivate, pollingInterval: 240000 }
  );
  const teams = isPrivate ? privateQuery.data : publicQuery.data?.teams;
  const sample = useMemo(() => {
    const logos = (teams || []).filter((team) => team.logoUri);
    for (let i = logos.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [logos[i], logos[j]] = [logos[j], logos[i]];
    }
    return logos.slice(0, 8);
  }, [teams]);

  const query = isPrivate ? privateQuery : publicQuery;
  const teamCount = isPrivate ? privateQuery.data?.length : publicQuery.data?.teamCount;
  const playerCount = isPrivate
    ? privateQuery.data?.reduce((total, team) => total + (team.players?.length || 0), 0)
    : publicQuery.data?.playerCount;

  return (
    <div className="card mt-4">
      <h3 className="card-title">Tournament Stats</h3>
      {query.isLoading ? (
        <p>Loading participants...</p>
      ) : query.isError || teamCount === undefined || playerCount === undefined ? (
        <p className="text-red-600">Failed to load participants.</p>
      ) : (
        <>
          <div className="stats-list">
            <div className="stats-item">
              <span className="stats-label">Teams Registered</span>
              <span className="stats-value">{teamCount}</span>
            </div>
            <div className="stats-item">
              <span className="stats-label">Players Registered</span>
              <span className="stats-value">{playerCount}</span>
            </div>
          </div>
          {sample.length > 0 && (
            <div className="flex flex-wrap gap-2 mt-4" aria-label="Participating teams">
              {sample.map((team) => (
                <TeamLogo key={team.teamId} name={team.teamName} logoUri={team.logoUri} />
              ))}
            </div>
          )}
        </>
      )}
    </div>
  );
};

export default ParticipantStats;
