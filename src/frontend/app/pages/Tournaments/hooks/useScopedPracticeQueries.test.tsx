import React from "react";
import { configureStore } from "@reduxjs/toolkit";
import { render, screen, waitFor } from "@testing-library/react";
import { Provider } from "react-redux";
import { baseApi } from "../../../store/baseApi";
import { useScopedPracticesQuery } from "./useScopedPracticeQueries";

const mockBaseQuery = jest.fn();
jest.mock("../../../store/baseApi", () => {
  const { createApi } = jest.requireActual("@reduxjs/toolkit/query/react");
  return {
    baseApi: createApi({
      reducerPath: "scopedTestApi",
      baseQuery: (...args: unknown[]) => mockBaseQuery(...args),
      endpoints: () => ({}),
    }),
  };
});

const Practices: React.FC<{ scope: string }> = ({ scope }) => {
  const { currentData, isFetching } = useScopedPracticesQuery(
    { cacheScope: scope }, { refetchOnMountOrArgChange: true }
  );
  return <div>{isFetching ? "Loading" : currentData?.map((practice) => practice.name).join(",")}</div>;
};

test("does not display another identity's cached or in-flight practices", async () => {
  let resolveSecond: (value: { data: { name: string }[] }) => void = () => { throw new Error("Missing request"); };
  mockBaseQuery.mockReset();
  mockBaseQuery.mockResolvedValueOnce({ data: [{ name: "Team A practice" }] });
  mockBaseQuery.mockImplementationOnce(() => new Promise((resolve) => { resolveSecond = resolve; }));
  const store = configureStore({
    reducer: { [baseApi.reducerPath]: baseApi.reducer },
    middleware: (getDefaultMiddleware) => getDefaultMiddleware().concat(baseApi.middleware),
  });
  const { rerender } = render(<Provider store={store}><Practices scope="user-a" /></Provider>);
  expect(await screen.findByText("Team A practice")).toBeInTheDocument();

  rerender(<Provider store={store}><Practices scope="user-b" /></Provider>);
  expect(screen.queryByText("Team A practice")).not.toBeInTheDocument();
  expect(screen.getByText("Loading")).toBeInTheDocument();
  resolveSecond({ data: [{ name: "Team B practice" }] });
  expect(await screen.findByText("Team B practice")).toBeInTheDocument();
  expect(mockBaseQuery).toHaveBeenCalledTimes(2);
  expect(mockBaseQuery.mock.calls[0][0]).toEqual({ url: "/api/v2/practices" });
});

test("ignores an earlier identity's response after switching", async () => {
  let resolveFirst: (value: { data: { name: string }[] }) => void = () => { throw new Error("Missing request"); };
  mockBaseQuery.mockReset();
  mockBaseQuery.mockImplementationOnce(() => new Promise((resolve) => { resolveFirst = resolve; }));
  mockBaseQuery.mockResolvedValueOnce({ data: [{ name: "Team B practice" }] });
  const store = configureStore({
    reducer: { [baseApi.reducerPath]: baseApi.reducer },
    middleware: (getDefaultMiddleware) => getDefaultMiddleware().concat(baseApi.middleware),
  });
  const { rerender } = render(<Provider store={store}><Practices scope="user-a" /></Provider>);
  await waitFor(() => expect(mockBaseQuery).toHaveBeenCalledTimes(1));
  rerender(<Provider store={store}><Practices scope="user-b" /></Provider>);
  expect(await screen.findByText("Team B practice")).toBeInTheDocument();

  resolveFirst({ data: [{ name: "Team A practice" }] });
  await waitFor(() => expect(mockBaseQuery).toHaveBeenCalledTimes(2));
  expect(screen.queryByText("Team A practice")).not.toBeInTheDocument();
  expect(screen.getByText("Team B practice")).toBeInTheDocument();
});
