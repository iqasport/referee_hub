import React, { useMemo, useRef, useState } from "react";
import { faCalendarAlt, faList } from "@fortawesome/free-solid-svg-icons";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { useSearchParams } from "react-router-dom";
import AddTournamentModal, { AddTournamentModalRef } from "./components/AddTournamentModal";
import AddPracticeModal from "./components/AddPracticeModal";
import PracticeList from "./components/PracticeList";
import Search from "./components/Search";
import TournamentCalendar from "./components/TournamentCalendar";
import { TournamentList } from "./components/TournamentList";
import { CalendarSkeleton } from "./components/TournamentSkeletons";
import { TournamentData } from "./components/TournamentsSection";
import { PracticeCalendarEvent } from "./components/TournamentCalendar";
import { useFilteredTournaments } from "./hooks/useFilteredTournaments";
import { convertToDisplayFormat, HIDE_OLD_EVENTS_AFTER_DAYS, useTournamentSections } from "./utils/tournamentUtils";
import { useTournamentsData } from "./hooks/useTournamentsData";
import { useScopedManagedTeamsQuery, useScopedPracticesQuery } from "./hooks/useScopedPracticeQueries";
import { useCurrentUser } from "../../CurrentUserContext";
import { PracticeViewModel } from "../../store/teamPracticesApi";

const DEFAULT_PAGE_SIZE = 20;

type ManagedTeam = NonNullable<ReturnType<typeof useScopedManagedTeamsQuery>["currentData"]>[number];

interface TournamentToolbarProps {
  isAnonymous: boolean;
  typeFilter: string;
  showOlderTournaments: boolean;
  onSearch: (term: string) => void;
  onTypeFilter: (type: string) => void;
  onShowOlderTournamentsChange: (showOlder: boolean) => void;
  viewMode: "list" | "calendar";
  onViewModeChange: (mode: "list" | "calendar") => void;
  modalRef: React.RefObject<AddTournamentModalRef>;
  managedTeams?: ManagedTeam[];
  skipPrivateQueries: boolean;
  practiceModalOpen: boolean;
  onPracticeModalOpenChange: (open: boolean) => void;
}

const TournamentToolbar: React.FC<TournamentToolbarProps> = ({
  isAnonymous,
  typeFilter,
  showOlderTournaments,
  onSearch,
  onTypeFilter,
  onShowOlderTournamentsChange,
  viewMode,
  onViewModeChange,
  modalRef,
  managedTeams,
  skipPrivateQueries,
  practiceModalOpen,
  onPracticeModalOpenChange,
}) => (
  <div className="tournament-page-container">
    <div className="tournament-page-header">
      <div className="tournament-search-wrapper">
        <Search
          onSearch={onSearch}
          onTypeFilter={onTypeFilter}
          selectedType={typeFilter}
          showOlderTournaments={showOlderTournaments}
          onShowOlderTournamentsChange={onShowOlderTournamentsChange}
        />
      </div>
      <div className="view-toggle" aria-label="Tournament view toggle">
        <button
          type="button"
          className={`view-toggle-btn${viewMode === "list" ? " active" : ""}`}
          onClick={() => onViewModeChange("list")}
          aria-label="List view"
          title="List view"
        >
          <FontAwesomeIcon icon={faList} />
        </button>
        <button
          type="button"
          className={`view-toggle-btn${viewMode === "calendar" ? " active" : ""}`}
          onClick={() => onViewModeChange("calendar")}
          aria-label="Calendar view"
          title="Calendar view"
        >
          <FontAwesomeIcon icon={faCalendarAlt} />
        </button>
      </div>
      {!isAnonymous && (
        <button onClick={() => modalRef.current?.openAdd()} className="btn btn-primary">
          Add Tournament
        </button>
      )}
      {!skipPrivateQueries && managedTeams?.some((team) => team.teamId) && (
        <button onClick={() => onPracticeModalOpenChange(true)} className="btn btn-primary">
          Schedule Practice
        </button>
      )}
    </div>
    {!isAnonymous && <AddTournamentModal ref={modalRef} />}
    {!skipPrivateQueries && managedTeams && (
      <AddPracticeModal
        open={practiceModalOpen}
        onClose={() => onPracticeModalOpenChange(false)}
        teams={managedTeams}
      />
    )}
  </div>
);

interface TournamentStatusProps {
  isManagedTeamsError: boolean;
  isPracticeError: boolean;
  isLoadingPractices: boolean;
  skipPrivateQueries: boolean;
}

const TournamentStatus: React.FC<TournamentStatusProps> = ({
  isManagedTeamsError,
  isPracticeError,
  isLoadingPractices,
  skipPrivateQueries,
}) => (
  <>
    {isManagedTeamsError && !skipPrivateQueries && (
      <div role="alert" className="tournament-error">Could not load teams for scheduling.</div>
    )}
    {isPracticeError && !skipPrivateQueries && (
      <div role="alert" className="tournament-error">Could not load your practices.</div>
    )}
    {isLoadingPractices && !skipPrivateQueries && (
      <div className="tournament-loading">Loading practices...</div>
    )}
  </>
);

interface TournamentResultsProps {
  isLoading: boolean;
  isError: boolean;
  viewMode: "list" | "calendar";
  calendarTournaments: TournamentData[];
  calendarPractices: PracticeCalendarEvent[];
  privateTournaments: TournamentData[];
  publicTournaments: TournamentData[];
  currentPage: number;
  totalCount: number;
  onPageChange: (page: number) => void;
  filteredPractices: PracticeViewModel[];
  cacheScope: string;
  searchTerm: string;
  typeFilter: string;
  showOlderTournaments: boolean;
}

const TournamentResults: React.FC<TournamentResultsProps> = ({
  isLoading,
  isError,
  viewMode,
  calendarTournaments,
  calendarPractices,
  privateTournaments,
  publicTournaments,
  currentPage,
  totalCount,
  onPageChange,
  filteredPractices,
  cacheScope,
  searchTerm,
  typeFilter,
  showOlderTournaments,
}) => {
  if (isLoading) {
    return viewMode === "calendar" ? <CalendarSkeleton /> : <div className="tournament-loading">Loading tournaments...</div>;
  }
  if (isError) return <div className="tournament-error">Error loading tournaments. Please try again.</div>;
  if (viewMode === "calendar") {
    return <TournamentCalendar tournaments={calendarTournaments} practices={calendarPractices} />;
  }
  return (
    <>
      <TournamentList
        isLoading={isLoading}
        isError={isError}
        privateTournaments={privateTournaments}
        publicTournaments={publicTournaments}
        currentPage={currentPage}
        totalCount={totalCount}
        onPageChange={onPageChange}
      />
      <PracticeList
        key={JSON.stringify([cacheScope, searchTerm, typeFilter, showOlderTournaments])}
        practices={filteredPractices}
        cacheScope={cacheScope}
      />
    </>
  );
};

const useTournamentSearchState = () => {
  const [searchParams, setSearchParams] = useSearchParams();
  const searchTerm = searchParams.get("q") || "";
  const typeFilter = searchParams.get("type") || "";
  const showOlderTournaments = searchParams.get("showOlder") === "1";
  const currentPage = parseInt(searchParams.get("page") || "1", 10);
  const viewParam = searchParams.get("view");
  const viewMode: "list" | "calendar" = viewParam === "calendar" ? "calendar" : "list";

  const updateParam = (key: string, value: string | null, resetPage = false) => {
    const params = new URLSearchParams(searchParams);
    if (value === null) {
      params.delete(key);
    } else {
      params.set(key, value);
    }
    if (resetPage) params.delete("page");
    setSearchParams(params);
  };

  const handleSearch = (term: string) => updateParam("q", term.trim() || null, true);
  const handleTypeFilter = (type: string) => updateParam("type", type || null, true);
  const handlePageChange = (page: number) => updateParam("page", page > 1 ? page.toString() : null);
  const handleShowOlderTournamentsChange = (showOlder: boolean) => updateParam("showOlder", showOlder ? "1" : null, true);
  const handleViewModeChange = (mode: "list" | "calendar") => updateParam("view", mode);

  return {
    searchTerm,
    typeFilter,
    showOlderTournaments,
    currentPage,
    viewMode,
    handleSearch,
    handleTypeFilter,
    handlePageChange,
    handleShowOlderTournamentsChange,
    handleViewModeChange,
    searchParams,
  };
};

const filterPractices = (
  practices: PracticeViewModel[] | undefined,
  searchTerm: string,
  typeFilter: string,
  showOlderTournaments: boolean,
  skipPrivateQueries: boolean,
): PracticeViewModel[] => {
  if (skipPrivateQueries || typeFilter) return [];
  const search = searchTerm.trim().toLowerCase();
  const cutoff = new Date();
  cutoff.setHours(0, 0, 0, 0);
  cutoff.setDate(cutoff.getDate() - HIDE_OLD_EVENTS_AFTER_DAYS);
  return (practices || []).filter((practice) => {
    const text = [practice.name, practice.teamName, practice.location, practice.description]
      .filter(Boolean).join(" ").toLowerCase();
    const end = new Date(practice.endsAt);
    return text.includes(search) &&
      (showOlderTournaments || Number.isNaN(end.getTime()) || end >= cutoff);
  });
};

const toCalendarPractice = (practice: PracticeViewModel): PracticeCalendarEvent => ({
  id: practice.id,
  title: practice.name,
  teamName: practice.teamName,
  startAt: practice.startsAt,
  timeZone: practice.timeZone,
  location: practice.location || undefined,
  isGuest: practice.isGuest,
});

const Tournament = () => {
  const {
    searchTerm,
    typeFilter,
    showOlderTournaments,
    currentPage,
    viewMode,
    handleSearch,
    handleTypeFilter,
    handlePageChange,
    handleShowOlderTournamentsChange,
    handleViewModeChange,
    searchParams,
  } = useTournamentSearchState();
  const modalRef = useRef<AddTournamentModalRef>(null);
  const [practiceModalOpen, setPracticeModalOpen] = useState(false);
  const { currentUser, isLoading: isCurrentUserLoading, isRefreshing: isCurrentUserRefreshing, isError: isCurrentUserError } = useCurrentUser();

  const { isAnonymous, isLoading, isError, allTournaments, paginatedTournaments, publicTournamentsFromApi } =
    useTournamentsData(searchTerm, currentPage, DEFAULT_PAGE_SIZE);
  const skipPrivateQueries = isAnonymous || isCurrentUserLoading || isCurrentUserRefreshing || isCurrentUserError || !currentUser?.userId;
  const cacheScope = JSON.stringify([currentUser?.userId || "", searchParams.get("impersonate") || ""]);
  const { currentData: practiceData, isFetching: isLoadingPractices, isError: isPracticeError } =
    useScopedPracticesQuery({ cacheScope }, { skip: skipPrivateQueries, refetchOnMountOrArgChange: true });
  const { currentData: managedTeamData, isFetching: isLoadingTeams, isError: isManagedTeamsError } =
    useScopedManagedTeamsQuery({ cacheScope }, { skip: skipPrivateQueries, refetchOnMountOrArgChange: true });
  const practices = isLoadingPractices ? undefined : practiceData;
  const managedTeams = isLoadingTeams ? undefined : managedTeamData;

  const { filteredAllTournaments, filteredPaginatedTournaments } = useFilteredTournaments(
    isAnonymous,
    currentPage,
    typeFilter,
    showOlderTournaments,
    publicTournamentsFromApi,
    allTournaments,
    paginatedTournaments
  );

  const { publicTournaments, privateTournaments, totalCount } = useTournamentSections(
    isAnonymous,
    filteredAllTournaments,
    filteredPaginatedTournaments
  );

  const calendarTournaments = useMemo(
    () => filteredAllTournaments.map(convertToDisplayFormat),
    [filteredAllTournaments]
  );

  const filteredPractices = useMemo(
    () => filterPractices(practices, searchTerm, typeFilter, showOlderTournaments, skipPrivateQueries),
    [practices, searchTerm, typeFilter, showOlderTournaments, skipPrivateQueries]
  );
  const calendarPractices = useMemo(() => filteredPractices.map(toCalendarPractice), [filteredPractices]);

  return (
    <>
      <TournamentToolbar
        isAnonymous={isAnonymous}
        typeFilter={typeFilter}
        showOlderTournaments={showOlderTournaments}
        onSearch={handleSearch}
        onTypeFilter={handleTypeFilter}
        onShowOlderTournamentsChange={handleShowOlderTournamentsChange}
        viewMode={viewMode}
        onViewModeChange={handleViewModeChange}
        modalRef={modalRef}
        managedTeams={managedTeams}
        skipPrivateQueries={skipPrivateQueries}
        practiceModalOpen={practiceModalOpen}
        onPracticeModalOpenChange={setPracticeModalOpen}
      />
      <TournamentStatus
        isManagedTeamsError={isManagedTeamsError}
        isPracticeError={isPracticeError}
        isLoadingPractices={isLoadingPractices}
        skipPrivateQueries={skipPrivateQueries}
      />
      <TournamentResults
        isLoading={isLoading}
        isError={isError}
        viewMode={viewMode}
        calendarTournaments={calendarTournaments}
        calendarPractices={calendarPractices}
        privateTournaments={privateTournaments}
        publicTournaments={publicTournaments}
        currentPage={currentPage}
        totalCount={totalCount}
        onPageChange={handlePageChange}
        filteredPractices={filteredPractices}
        cacheScope={cacheScope}
        searchTerm={searchTerm}
        typeFilter={typeFilter}
        showOlderTournaments={showOlderTournaments}
      />
    </>
  );
};

export default Tournament;
