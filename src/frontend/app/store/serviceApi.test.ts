/** @jest-environment node */
import { configureStore } from "@reduxjs/toolkit";
import { serviceApi } from "./serviceApi";

const NativeRequest = global.Request;

const createStore = () => configureStore({
  reducer: { [serviceApi.reducerPath]: serviceApi.reducer },
  middleware: getDefaultMiddleware => getDefaultMiddleware().concat(serviceApi.middleware),
});

beforeAll(() => {
  global.location = new URL("http://localhost/") as Location;
  global.Request = class extends NativeRequest {
    constructor(input: RequestInfo | URL, init?: RequestInit) {
      super(typeof input === "string" && input.startsWith("/") ? `http://localhost${input}` : input, init);
    }
  };
});

afterAll(() => {
  global.Request = NativeRequest;
});

afterEach(() => {
  jest.restoreAllMocks();
});

it("keeps team-management invalidation scoped to the affected team", async () => {
  const fetchMock = jest.spyOn(global, "fetch").mockImplementation(async (request: Request) => {
    if (request.method === "GET") {
      return new Response(JSON.stringify({ teamId: request.url.includes("TE_1") ? "TE_1" : "TE_2" }), {
        headers: { "Content-Type": "application/json" },
      });
    }
    return new Response(null, { status: 204 });
  });
  const store = createStore();
  const first = store.dispatch(serviceApi.endpoints.getTeamManagement.initiate({ teamId: "TE_1" }));
  const second = store.dispatch(serviceApi.endpoints.getTeamManagement.initiate({ teamId: "TE_2" }));
  await Promise.all([first, second]);

  await store.dispatch(serviceApi.endpoints.revokeInvite.initiate({ teamId: "TE_1", invitationId: "TI_1" }));
  for (let i = 0; i < 50 && fetchMock.mock.calls.length < 4; i++) {
    await new Promise(resolve => setTimeout(resolve, 10));
  }

  const requests = fetchMock.mock.calls.map(([request]) => request as Request);
  expect(requests.filter(request => request.method === "GET" && request.url.includes("TE_1"))).toHaveLength(2);
  expect(requests.filter(request => request.method === "GET" && request.url.includes("TE_2"))).toHaveLength(1);
  expect(requests.find(request => request.method === "DELETE")?.url).toContain("/TE_1/invites/TI_1");
  first.unsubscribe();
  second.unsubscribe();
  store.dispatch(serviceApi.util.resetApiState());
});

it("optimistically updates transfer settings and rolls back a failed save", async () => {
  let finishSave: (response: Response) => void;
  const saveResponse = new Promise<Response>(resolve => { finishSave = resolve; });
  const fetchMock = jest.spyOn(global, "fetch").mockImplementation(async (request: Request) => (
    request.method === "GET"
      ? new Response(JSON.stringify({ autoApproveInternalTransfers: false }), {
        headers: { "Content-Type": "application/json" },
      })
      : saveResponse
  ));
  const store = createStore();
  const query = store.dispatch(serviceApi.endpoints.getNgbTransferSettings.initiate({ ngb: "USA" }));
  await query;

  const mutation = store.dispatch(serviceApi.endpoints.updateNgbTransferSettings.initiate({
    ngb: "USA",
    ngbTransferSettingsRequest: { autoApproveInternalTransfers: true },
  }));
  const selectSettings = () => serviceApi.endpoints.getNgbTransferSettings.select({ ngb: "USA" })(store.getState()).data;
  expect(selectSettings()?.autoApproveInternalTransfers).toBe(true);

  finishSave(new Response(null, { status: 500 }));
  await mutation;
  const request = fetchMock.mock.calls.map(([arg]) => arg as Request).find(arg => arg.method === "PUT");
  expect(await request.clone().json()).toEqual({ autoApproveInternalTransfers: true });
  expect(selectSettings()?.autoApproveInternalTransfers).toBe(false);
  query.unsubscribe();
  store.dispatch(serviceApi.util.resetApiState());
});
