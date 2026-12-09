import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";
import { flushPromises } from "@vue/test-utils";
import { useInzageProcedure } from "../use-inzage-procedure";
import toast, { messages } from "@/stores/toast";
import type { InzageProcedure } from "../../types";

const fetchMock = vi.fn();

const jsonResponse = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/json" }
  });

const calls = () =>
  fetchMock.mock.calls.map(([request, init]) => {
    const url = typeof request === "string" ? request : request.url;
    const method = (typeof request === "string" ? init?.method : request.method) ?? "GET";
    const body = typeof request === "string" ? init?.body : undefined;

    return { url, method, body: body ? JSON.parse(body) : undefined };
  });

const lastCall = () => calls().at(-1)!;

const createInzage = (overrides: Partial<InzageProcedure> = {}): InzageProcedure => ({
  publicatie: "pub-1",
  toelichting: "Toelichting",
  beschikbaarRechtsmiddel: "zienswijze",
  datumBeginInzagetermijn: "2026-06-01",
  datumEindeInzagetermijn: "2026-07-01",
  automatischIntrekken: false,
  ...overrides
});

const setup = async (existing: InzageProcedure[] = []) => {
  fetchMock.mockResolvedValueOnce(jsonResponse({ results: existing, count: existing.length }));

  const result = useInzageProcedure("pub-1");
  await flushPromises();

  return result;
};

describe("useInzageProcedure", () => {
  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
    [...messages].forEach((m) => toast.remove(m));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("does not fetch or submit without a publicatie", async () => {
    const { inzageProcedure, submitInzageProcedure } = useInzageProcedure(undefined);
    await flushPromises();

    inzageProcedure.value = createInzage();
    await submitInzageProcedure();

    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("loads the inzage-procedure of the publicatie", async () => {
    const { inzageProcedure } = await setup([createInzage({ uuid: "inz-1" })]);

    expect(calls()[0]).toMatchObject({
      url: "/api/v3/inzageprocedure?publicatie=pub-1",
      method: "GET"
    });
    expect(inzageProcedure.value?.uuid).toBe("inz-1");
  });

  it("is empty when the publicatie has no inzage-procedure", async () => {
    const { inzageProcedure } = await setup();

    expect(inzageProcedure.value).toBeNull();
  });

  it("does nothing on submit when there is no inzage-procedure", async () => {
    const { submitInzageProcedure } = await setup();

    await submitInzageProcedure();

    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("creates a new inzage-procedure linked to the publicatie", async () => {
    const { inzageProcedure, submitInzageProcedure } = await setup();

    fetchMock.mockResolvedValueOnce(jsonResponse(createInzage({ uuid: "inz-new" })));
    inzageProcedure.value = createInzage({ publicatie: "" });
    await submitInzageProcedure();

    expect(lastCall()).toMatchObject({
      url: "/api/v3/inzageprocedure",
      method: "POST",
      body: { publicatie: "pub-1", beschikbaarRechtsmiddel: "zienswijze" }
    });
    expect(inzageProcedure.value?.uuid).toBe("inz-new");
  });

  it("updates an existing inzage-procedure", async () => {
    const { inzageProcedure, submitInzageProcedure } = await setup([
      createInzage({ uuid: "inz-1" })
    ]);

    fetchMock.mockResolvedValueOnce(
      jsonResponse(createInzage({ uuid: "inz-1", toelichting: "Gewijzigd" }))
    );
    inzageProcedure.value = { ...inzageProcedure.value!, toelichting: "Gewijzigd" };
    await submitInzageProcedure();

    expect(lastCall()).toMatchObject({
      url: "/api/v3/inzageprocedure/inz-1",
      method: "PUT",
      body: { uuid: "inz-1", toelichting: "Gewijzigd" }
    });
    expect(inzageProcedure.value?.toelichting).toBe("Gewijzigd");
  });

  it("deletes an existing inzage-procedure marked for deletion", async () => {
    const { inzageProcedure, submitInzageProcedure } = await setup([
      createInzage({ uuid: "inz-1" })
    ]);

    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));
    inzageProcedure.value = { ...inzageProcedure.value!, pendingAction: "delete" };
    await submitInzageProcedure();

    expect(lastCall()).toMatchObject({ url: "/api/v3/inzageprocedure/inz-1", method: "DELETE" });
    expect(inzageProcedure.value).toBeNull();
  });

  it("discards an unsaved inzage-procedure marked for deletion without calling the api", async () => {
    const { inzageProcedure, submitInzageProcedure } = await setup();

    inzageProcedure.value = createInzage({ pendingAction: "delete" });
    await submitInzageProcedure();

    expect(fetchMock).toHaveBeenCalledTimes(1);
    expect(inzageProcedure.value).toBeNull();
  });

  it("explains a validation error (422) and throws", async () => {
    const { inzageProcedure, submitInzageProcedure } = await setup();

    fetchMock.mockResolvedValueOnce(jsonResponse({ errors: {} }, 422));
    inzageProcedure.value = createInzage();

    await expect(submitInzageProcedure()).rejects.toThrow("submitInzageProcedure");

    expect(messages).toHaveLength(1);
    expect(messages[0]).toMatchObject({ type: "error" });
    expect(messages[0]!.text).toContain("begindatum");
  });

  it("reports a failed delete and keeps the inzage-procedure", async () => {
    const { inzageProcedure, submitInzageProcedure } = await setup([
      createInzage({ uuid: "inz-1" })
    ]);

    fetchMock.mockResolvedValueOnce(new Response("boom", { status: 500 }));
    inzageProcedure.value = { ...inzageProcedure.value!, pendingAction: "delete" };

    await expect(submitInzageProcedure()).rejects.toThrow("submitInzageProcedure");

    expect(messages.at(-1)!.text).toContain("kon niet worden verwijderd");
    expect(inzageProcedure.value?.uuid).toBe("inz-1");
  });
});
