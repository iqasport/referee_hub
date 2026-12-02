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
import { useFilteredTournaments } from "./hooks/useFilteredTournaments";
import { convertToDisplayFormat, HIDE_OLD_EVENTS_AFTER_DAYS, useTournamentSections } from "./utils/tournamentUtils";
import { useTournamentsData } from "./hooks/useTournamentsData";
import { useScopedManagedTeamsQuery, useScopedPracticesQuery } from "./hooks/useScopedPracticeQueries";
import { useCurrentUser } from "../../CurrentUserContext";

const DEFAULT_PAGE_SIZE = 20;

const Tournament = () => {
  const [searchParams, setSearchParams] = useSearchParams();
  const searchTerm = searchParams.get("q") || "";
  const typeFilter = searchParams.get("type") || "";
  const showOlderTournaments = searchParams.get("showOlder") === "1";
  const currentPage = parseInt(searchParams.get("page") || "1", 10);
  const viewParam = searchParams.get("view");
  const viewMode: "list" | "calendar" = viewParam === "calendar" ? "calendar" : "list";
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

  const filteredPractices = useMemo(() => {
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
  }, [practices, searchTerm, typeFilter, showOlderTournaments, skipPrivateQueries]);

  const calendarPractices = useMemo(() => filteredPractices.map((practice) => ({
    id: practice.id,
    title: practice.name,
    teamName: practice.teamName,
    startAt: practice.startsAt,
    timeZone: practice.timeZone,
    location: practice.location || undefined,
    isGuest: practice.isGuest,
  })), [filteredPractices]);

  const handleSearch = (term: string) => {
    const params = new URLSearchParams(searchParams);
    if (term.trim()) {
      params.set("q", term.trim());
    } else {
      params.delete("q");
    }
    params.delete("page");
    setSearchParams(params);
  };

  const handleTypeFilter = (type: string) => {
    const params = new URLSearchParams(searchParams);
    if (type) {
      params.set("type", type);
    } else {
      params.delete("type");
    }
    params.delete("page");
    setSearchParams(params);
  };

  const handlePageChange = (page: number) => {
    const params = new URLSearchParams(searchParams);
    if (page > 1) {
      params.set("page", page.toString());
    } else {
      params.delete("page");
    }
    setSearchParams(params);
  };

  const handleShowOlderTournamentsChange = (showOlder: boolean) => {
    const params = new URLSearchParams(searchParams);
    if (showOlder) {
      params.set("showOlder", "1");
    } else {
      params.delete("showOlder");
    }
    params.delete("page");
    setSearchParams(params);
  };

  const handleViewModeChange = (mode: "list" | "calendar") => {
    const params = new URLSearchParams(searchParams);
    params.set("view", mode);
    setSearchParams(params);
  };

  return (
    <>
      <div className="tournament-page-container">
        <div className="tournament-page-header">
          <div className="tournament-search-wrapper">
            <Search
              onSearch={handleSearch}
              onTypeFilter={handleTypeFilter}
              selectedType={typeFilter}
              showOlderTournaments={showOlderTournaments}
              onShowOlderTournamentsChange={handleShowOlderTournamentsChange}
            />
          </div>
          <div className="view-toggle" aria-label="Tournament view toggle">
            <button
              type="button"
              className={`view-toggle-btn${viewMode === "list" ? " active" : ""}`}
              onClick={() => handleViewModeChange("list")}
              aria-label="List view"
              title="List view"
            >
              <FontAwesomeIcon icon={faList} />
            </button>
            <button
              type="button"
              className={`view-toggle-btn${viewMode === "calendar" ? " active" : ""}`}
              onClick={() => handleViewModeChange("calendar")}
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
            <button onClick={() => setPracticeModalOpen(true)} className="btn btn-primary">
              Schedule Practice
            </button>
          )}
        </div>

        {!isAnonymous && <AddTournamentModal ref={modalRef} />}
        {!skipPrivateQueries && managedTeams && (
          <AddPracticeModal open={practiceModalOpen} onClose={() => setPracticeModalOpen(false)} teams={managedTeams} />
        )}
      </div>

      {isManagedTeamsError && !skipPrivateQueries && <div role="alert" className="tournament-error">Could not load teams for scheduling.</div>}
      {isPracticeError && !skipPrivateQueries && <div role="alert" className="tournament-error">Could not load your practices.</div>}
      {isLoadingPractices && !skipPrivateQueries && <div className="tournament-loading">Loading practices...</div>}

      {isLoading && viewMode === "calendar" ? (
        <CalendarSkeleton />
      ) : isLoading ? (
        <div className="tournament-loading">Loading tournaments...</div>
      ) : isError ? (
        <div className="tournament-error">Error loading tournaments. Please try again.</div>
      ) : viewMode === "calendar" ? (
        <TournamentCalendar tournaments={calendarTournaments} practices={calendarPractices} />
      ) : (
        <>
          <TournamentList
            isLoading={isLoading}
            isError={isError}
            privateTournaments={privateTournaments}
            publicTournaments={publicTournaments}
            currentPage={currentPage}
            totalCount={totalCount}
            onPageChange={handlePageChange}
          />
          <PracticeList key={JSON.stringify([cacheScope, searchTerm, typeFilter, showOlderTournaments])} practices={filteredPractices} cacheScope={cacheScope} />
        </>
      )}
    </>
  );
};

export default Tournament;
