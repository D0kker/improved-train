import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { cleanup, fireEvent, screen, within } from "@testing-library/react";
import { renderWithIntl } from "./render-with-intl.tsx";
import { LiveMatchView } from "../app/match/live/live-match-view.tsx";
import { GET as catalog } from "../app/api/assets/champion-catalog/route.ts";
import { GET as image } from "../app/api/assets/champions/[championId]/route.ts";

const original = globalThis.fetch;
afterEach(() => {
  cleanup();
  globalThis.fetch = original;
});

test("catalog resolves numeric keys and localizes without assuming image filenames", async () => {
  const urls: string[] = [];
  globalThis.fetch = async (input) => {
    urls.push(String(input));
    if (String(input).includes("champion.json"))
      return Response.json({
        data: {
          MonkeyKing: {
            key: "62",
            name: "Wukong",
            image: { full: "MonkeyKing.png" },
          },
          FiddleSticks: {
            key: "9",
            name: "Fiddlesticks",
            image: { full: "FiddleSticks.png" },
          },
        },
      });
    return new Response(new Uint8Array([137, 80, 78, 71]), {
      headers: { "Content-Type": "image/png" },
    });
  };
  for (const [locale, dataLocale] of [
    ["es", "es_MX"],
    ["en", "en_US"],
    ["pt-BR", "pt_BR"],
  ]) {
    const response = await catalog(
      new Request(`http://local/api?locale=${locale}`),
    );
    assert.deepEqual(await response.json(), {
      "62": "Wukong",
      "9": "Fiddlesticks",
    });
    assert.match(
      urls.at(-1)!,
      new RegExp(`/data/${dataLocale}/champion.json$`),
    );
  }
  assert.equal(
    (
      await image(new Request("http://local"), {
        params: Promise.resolve({ championId: "62" }),
      })
    ).status,
    200,
  );
  assert.match(urls.at(-1)!, /\/img\/champion\/MonkeyKing\.png$/);
  assert.equal(
    (
      await image(new Request("http://local"), {
        params: Promise.resolve({ championId: "99999" }),
      })
    ).status,
    404,
  );
});

test("live renders portrait, champion and player, with unknown and failed-image fallbacks", async () => {
  let catalogCalls = 0;
  globalThis.fetch = async (input) => {
    if (String(input).includes("champion-catalog")) {
      catalogCalls++;
      return Response.json({ "62": "Wukong" });
    }
    return Response.json({
      gameId: 1,
      queueId: 420,
      gameStartTime: "2026-01-01T00:00:00Z",
      gameLengthSeconds: 100,
      participants: [
        {
          puuid: "one",
          gameName: "Ana",
          tagLine: "LAN",
          championId: 62,
          teamId: 100,
        },
        {
          puuid: "two",
          gameName: "Beto",
          tagLine: "LAN",
          championId: 99999,
          teamId: 100,
        },
      ],
    });
  };
  renderWithIntl(<LiveMatchView ownerPuuid="one" platformRegion="la1" />);
  const portrait = await screen.findByRole("img", { name: /Wukong/ });
  const row = portrait.closest("li")!;
  assert.ok(within(row).getByText("Wukong"));
  assert.ok(within(row).getByText("Ana"));
  assert.equal(portrait.getAttribute("src"), "/api/assets/champions/62");
  assert.ok(screen.getByText("Campeón desconocido"));
  assert.doesNotMatch(document.body.textContent!, /99999|Champion ID/);
  assert.equal(catalogCalls, 1);
  fireEvent.error(portrait);
  assert.ok(row.querySelector(".champion-icon-fallback"));
});

test("loading and unavailable catalog never display numeric IDs", async () => {
  let finish!: (response: Response) => void;
  globalThis.fetch = async (input) =>
    String(input).includes("champion-catalog")
      ? new Promise<Response>((resolve) => {
          finish = resolve;
        })
      : Response.json({
          gameId: 1,
          queueId: 420,
          gameStartTime: "2026-01-01T00:00:00Z",
          gameLengthSeconds: 100,
          participants: [{ gameName: "Ana", championId: 45, teamId: 100 }],
        });
  renderWithIntl(<LiveMatchView ownerPuuid="one" />, "en");
  assert.ok(await screen.findByText("Loading champion…"));
  assert.doesNotMatch(document.body.textContent!, /Champion \(ID\)/);
  assert.equal(screen.queryByText(/^45$/), null);
  finish(new Response(null, { status: 503 }));
  assert.ok(await screen.findByText("Unknown champion"));
});
