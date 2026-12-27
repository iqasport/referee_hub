import Bugsnag from "@bugsnag/js";
import React, { useEffect, useState, lazy, Suspense } from "react";
import { BrowserRouter, Navigate, Route, Routes } from "react-router-dom";

import { CurrentUserProvider, useCurrentUser } from "./CurrentUserContext";
import Avatar from "./components/Avatar";
import NotificationCenter from "./components/NotificationCenter/NotificationCenter";
import Loader from "./components/Loader";
import { getDefaultRedirect } from "./routeUtils";

const PUBLIC_ROUTE_PATTERNS = [/^\/privacy\/?$/, /^\/tournaments\/?$/, /^\/tournaments\/[^/]+\/?$/, /^\/practice-invitation\/?$/];

function getErrorStatus(error: unknown): number | undefined {
  if (!error || typeof error !== "object") {
    return undefined;
  }

  const candidate = error as { status?: unknown };
  return typeof candidate.status === "number" ? candidate.status : undefined;
}

const PrivacyPolicy = lazy(() => import("./pages/PrivacyPolicy"));
const RefereeProfile = lazy(() => import("./pages/RefereeProfile"));
const Admin = lazy(() => import("./pages/Admin"));
const Test = lazy(() => import("./pages/Test"));
const StartTest = lazy(() => import("./pages/StartTest"));
const NgbProfile = lazy(() => import("./pages/NgbProfile"));
const ImportWizard = lazy(() => import("./pages/ImportWizard"));
const RefereeTests = lazy(() => import("./pages/RefereeTests"));
const Tournament = lazy(() => import("./pages/Tournaments"));
const TournamentDetails = lazy(() => import("./pages/Tournaments/TournamentId"));
const TeamView = lazy(() => import("./pages/TeamView"));
const TeamManagement = lazy(() => import("./pages/TeamManagement"));
const PracticeInvitation = lazy(() => import("./pages/Tournaments/PracticeInvitation"));

const isConcreteNgbId = (ngb: unknown): ngb is string => typeof ngb === "string" && ngb.length > 0 && ngb !== "ANY";
type UserRole = { roleType?: string };
type NgbAdminRole = UserRole & { ngb?: string };
const isNgbAdminRole = (role: UserRole): role is NgbAdminRole => role.roleType === "NgbAdmin";
const isPublicPath = (pathname: string) => PUBLIC_ROUTE_PATTERNS.some((pattern) => pattern.test(pathname));

type CurrentUser = ReturnType<typeof useCurrentUser>["currentUser"];

const useAppSideEffects = (
  currentUser: CurrentUser,
  roles: string[],
  ownedNgbIds: string[],
  isPublicRoute: boolean,
  bugsnagEnabled: boolean,
  error: unknown,
  isError: boolean,
  isLoading: boolean,
) => {
  const [redirectTo, setRedirectTo] = useState<string>();
  useEffect(() => {
    const status = getErrorStatus(error);
    const shouldRedirectToSignIn = status === 401 || status === 403;

    if (!isLoading && isError && shouldRedirectToSignIn && !isPublicRoute) {
      window.location.href = `${window.location.origin}/sign_in`;
    }
  }, [isError, isLoading, isPublicRoute, error]);

  useEffect(() => {
    if (currentUser) {
      setRedirectTo(getDefaultRedirect(currentUser.userId, roles, ownedNgbIds[0]));
    }
  }, [currentUser, roles]);

  useEffect(() => {
    if (bugsnagEnabled && currentUser?.userId) {
      Bugsnag.setUser(currentUser.userId);
    }
  }, [bugsnagEnabled, currentUser?.userId]);

  return redirectTo;
};

interface AppHeaderProps {
  currentUser: CurrentUser;
  roles: string[];
  ownedNgbIds: string[];
  isPublicRoute: boolean;
  isLoading: boolean;
}

const AppHeader: React.FC<AppHeaderProps> = ({ currentUser, roles, ownedNgbIds, isPublicRoute, isLoading }) => {
  const shouldShowSignInButton = isPublicRoute && !isLoading && !currentUser;
  const signInHref =
    window.location.pathname === "/practice-invitation"
      ? `/sign_in?returnUrl=${encodeURIComponent(window.location.pathname + window.location.search + window.location.hash)}`
      : "/sign_in";

  return (
    <div className="bg-navy-blue text-right text-white py-3 px-10 flex items-center justify-end">
      <p className="flex-shrink mx-8">Management Hub</p>
      {shouldShowSignInButton && (
        <a
          href={signInHref}
          className="inline-flex items-center px-4 py-2 mr-4 text-sm font-semibold rounded bg-white text-navy-blue hover:bg-gray-100"
        >
          Sign In
        </a>
      )}
      {currentUser && <NotificationCenter currentUserId={currentUser.userId ?? ""} />}
      {currentUser && (
        <Avatar
          firstName={currentUser.firstName ?? ""}
          lastName={currentUser.lastName ?? ""}
          roles={roles}
          userId={currentUser.userId ?? ""}
          ownedNgbId={ownedNgbIds[0]}
          enabledFeatures={[]}
        />
      )}
    </div>
  );
};

const AppRoutes: React.FC<{ redirectTo?: string }> = ({ redirectTo }) => (
  <Routes>
    <Route path="/" element={(redirectTo && <Navigate to={redirectTo} replace />) || <></>} />
    <Route path="/privacy" element={<PrivacyPolicy />} />
    <Route path="/referees/:refereeId" element={<RefereeProfile />} />
    <Route path="/admin" element={<Admin />} />
    <Route path="/admin/tests/:testId" element={<Test />} />
    <Route path="/referees/:refereeId/tests/:testId" element={<StartTest />} />
    <Route path="/national_governing_bodies/:ngbId" element={<NgbProfile />} />
    <Route path="/import/:importScope/:scopeId" element={<ImportWizard />} />
    <Route path="/referees/:refereeId/tests" element={<RefereeTests />} />
    <Route path="/tournaments" element={<Tournament />} />
    <Route path="/practice-invitation" element={<PracticeInvitation />} />
    <Route path="/tournaments/:tournamentId" element={<TournamentDetails />} />
    <Route path="/teams/:teamId" element={<TeamView />} />
    <Route path="/teams/:teamId/manage" element={<TeamManagement />} />
  </Routes>
);

const AppContent = () => {
  const isPublicRoute = isPublicPath(window.location.pathname);
  const bugsnagEnabled = Boolean(process.env.BUGSNAG_API_KEY);
  const { currentUser, error, isError, isLoading } = useCurrentUser();
  const roles = currentUser?.roles?.map((r) => r.roleType).filter((r): r is string => typeof r === "string") ?? [];
  const ownedNgbIds = currentUser?.roles
    ?.filter(isNgbAdminRole)
    .map((r) => r.ngb)
    .filter(isConcreteNgbId) ?? [];
  const redirectTo = useAppSideEffects(
    currentUser,
    roles,
    ownedNgbIds,
    isPublicRoute,
    bugsnagEnabled,
    error,
    isError,
    isLoading,
  );

  if (!isPublicRoute && isLoading === true) return <Loader />;

  return (
    <Suspense fallback={<Loader />}>
      <BrowserRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }}>
        <div>
          <AppHeader
            currentUser={currentUser}
            roles={roles}
            ownedNgbIds={ownedNgbIds}
            isPublicRoute={isPublicRoute}
            isLoading={isLoading}
          />
          <AppRoutes redirectTo={redirectTo} />
        </div>
      </BrowserRouter>
    </Suspense>
  );
};

const App = () => {
  return (
    <CurrentUserProvider>
      <AppContent />
    </CurrentUserProvider>
  );
};

export default App;
