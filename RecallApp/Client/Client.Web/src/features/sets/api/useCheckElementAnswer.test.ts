import { QueryClient } from "@tanstack/react-query";
import { describe, expect, it } from "vitest";

import { elementsKeys } from "./elementsKeys";
import { refreshAfterCheckError } from "./useCheckElementAnswer";
import { setsKeys } from "./setsKeys";

const SET_ID = "s1";

function clientWithCachedSet(): QueryClient {
  const queryClient = new QueryClient();
  queryClient.setQueryData(setsKeys.detail(SET_ID), { id: SET_ID, title: "Набор" });
  queryClient.setQueryData(elementsKeys.paged(SET_ID), { pages: [], pageParams: [] });
  return queryClient;
}

const detailData = (queryClient: QueryClient) =>
  queryClient.getQueryData(setsKeys.detail(SET_ID));
const pagedState = (queryClient: QueryClient) =>
  queryClient.getQueryState(elementsKeys.paged(SET_ID));

// Набор удалён в другом окне: данные сбрасываются, следующее чтение покажет «Не удалось загрузить набор».
describe("refreshAfterCheckError", () => {
  it("resets the set and its elements when the set is gone", async () => {
    const queryClient = clientWithCachedSet();

    refreshAfterCheckError(queryClient, SET_ID, "Set.NotFound");

    await expect
      .poll(() => detailData(queryClient))
      .toBeUndefined();
    expect(pagedState(queryClient)?.data).toBeUndefined();
  });

  // Удалён только элемент: списки помечаются устаревшими, живой набор остаётся в кэше.
  it("invalidates the element lists but keeps the set when only the element is gone", async () => {
    const queryClient = clientWithCachedSet();

    refreshAfterCheckError(queryClient, SET_ID, "Element.NotFound");

    expect(pagedState(queryClient)?.isInvalidated).toBe(true);
    expect(pagedState(queryClient)?.data).toBeDefined();
    expect(detailData(queryClient)).toBeDefined();
  });

  it("touches nothing for other codes", () => {
    const queryClient = clientWithCachedSet();

    refreshAfterCheckError(queryClient, SET_ID, "Element.AnswerInvalid");
    refreshAfterCheckError(queryClient, SET_ID, null);

    expect(detailData(queryClient)).toBeDefined();
    expect(pagedState(queryClient)?.isInvalidated).toBe(false);
  });
});
