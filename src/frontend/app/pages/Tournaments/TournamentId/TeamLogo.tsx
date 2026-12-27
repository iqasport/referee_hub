import React from "react";

interface TeamLogoProps {
  name?: string | null;
  logoUri?: string | null;
}

const TeamLogo: React.FC<TeamLogoProps> = ({ name, logoUri }) => (
  logoUri ? (
    <img
      src={logoUri}
      alt={`${name || "Team"} logo`}
      className="w-10 h-10 rounded-full object-contain flex-shrink-0 border border-gray-200 bg-white"
    />
  ) : null
);

export default TeamLogo;
