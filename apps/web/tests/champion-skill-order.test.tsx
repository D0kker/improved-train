import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { NextIntlClientProvider } from "next-intl";
import { messages } from "../src/i18n/messages";
import {
  ChampionSkillOrder,
  type SkillOrderSection,
} from "../src/champion-skill-order";
import { LoadoutTooltips } from "../src/champion-loadout-view";
import type { Ability } from "../src/champion-loadout";

afterEach(cleanup);
const abilities: Ability[] = [
  "Passive",
  "Light Binding",
  "Prismatic Barrier",
  "Lucent Singularity",
  "Final Spark",
].map((name) => ({
  name,
  description: `${name} official description`,
  image: "/example.png",
  cooldown: [8, 7, 6, 5, 4],
}));
const ranks: Record<string, number> = {};
const observed = [
  "E",
  "Q",
  "W",
  "E",
  "E",
  "R",
  "E",
  "Q",
  "E",
  "Q",
  "R",
  "Q",
  "Q",
  "W",
  "W",
  "R",
  "W",
  "W",
];
const full: SkillOrderSection = {
  status: "available",
  priority: ["E", "Q", "W"],
  sequence: observed.map((ability, index) => ({
    position: index + 1,
    championLevel: null,
    ability,
    rank: (ranks[ability] = (ranks[ability] ?? 0) + 1),
  })),
  winRate: 54.32,
  pickRate: 62.15,
  eligibleObservations: 103,
  observations: 64,
  wins: 35,
  coverage: {
    totalObservations: 110,
    timelineObservations: 108,
    validObservations: 103,
    completeObservations: 88,
    excludedObservations: 7,
  },
  isComplete: true,
  axis: "learningPosition",
  selection: "completeSequence",
  prefixLength: 18,
};
function view(
  section: SkillOrderSection | undefined,
  locale: "es" | "en" | "pt-BR" = "es",
  loading = false,
  error?: number,
) {
  return render(
    <NextIntlClientProvider locale={locale} messages={messages[locale]}>
      <LoadoutTooltips>
        <ChampionSkillOrder
          section={section}
          abilities={abilities}
          loading={loading}
          error={error}
        />
      </LoadoutTooltips>
    </NextIntlClientProvider>,
  );
}
for (const locale of ["es", "en", "pt-BR"] as const) {
  test(`skill order keeps one observed sequence and localized statistics (${locale})`, () => {
    view(full, locale);
    assert.ok(
      screen.getByRole("heading", {
        name: messages[locale].insights.skillOrder,
      }),
    );
    const matrix = screen.getByRole("table");
    assert.equal(within(matrix).getAllByRole("columnheader").length, 19);
    assert.equal(within(matrix).getAllByRole("rowheader").length, 4);
    assert.equal(
      matrix.querySelectorAll(".skill-order-cell-active").length,
      18,
    );
    for (const position of Array.from({ length: 18 }, (_, i) => i + 1)) {
      const column = [...matrix.querySelectorAll("tbody tr")].map(
        (row) => row.children[position],
      );
      assert.equal(
        column.filter((cell) => cell.querySelector("button")).length,
        1,
      );
    }
    assert.equal(matrix.querySelectorAll(".skill-order-ability").length, 4);
    assert.equal(
      within(matrix).queryByRole("button", { name: "P · Passive" }),
      null,
    );
    assert.ok(
      document
        .querySelector(".skill-order-priority")!
        .textContent!.includes("E > Q > W"),
    );
    assert.match(
      document.querySelector(".skill-order-winrate")!.textContent!,
      locale === "en" ? /54\.32%/ : /54,32%/,
    );
    assert.ok(
      document
        .querySelector(".skill-order-summary")!
        .textContent!.includes(locale === "en" ? "62.15%" : "62,15%"),
    );
    assert.equal(
      document.querySelector(".skill-order-summary .tier-wilson"),
      null,
    );
    assert.equal(document.querySelector(".skill-order-partial"), null);
    const region = screen.getByRole("region", {
      name: messages[locale].insights.skillOrderMatrix,
    });
    assert.equal(region.getAttribute("tabindex"), "0");
    assert.ok(region.getAttribute("aria-describedby"));
  });
}
test("partial sequences leave unobserved positions empty and do not invent a priority", () => {
  view({
    ...full,
    status: "partial",
    sequence: full.sequence.slice(0, 7),
    priority: [],
    isComplete: false,
    prefixLength: 7,
    selection: "observedPrefix",
  });
  assert.ok(screen.getByText("Secuencia parcial"));
  assert.equal(document.querySelectorAll(".skill-order-cell-active").length, 7);
  const lateColumns = [
    ...document.querySelectorAll(".skill-order-matrix tbody tr"),
  ].flatMap((row) => [...row.children].slice(8));
  assert.ok(lateColumns.every((cell) => cell.querySelector("button") === null));
  assert.ok(screen.getByLabelText("Prioridad no determinada"));
});
test("ability and active cell tooltips work with keyboard, click and dismissal", async () => {
  const user = userEvent.setup();
  view(full);
  await user.tab();
  assert.equal(
    document.activeElement,
    screen.getByRole("region", { name: "Matriz del orden de habilidades" }),
  );
  await user.tab();
  const icon = screen.getByRole("button", { name: "Q · Light Binding" });
  assert.equal(document.activeElement, icon);
  assert.match(
    screen.getByRole("tooltip").textContent!,
    /official description/,
  );
  assert.match(
    screen.getByRole("tooltip").textContent!,
    /8 \/ 7 \/ 6 \/ 5 \/ 4/,
  );
  await user.keyboard("{Escape}");
  assert.equal(screen.queryByRole("tooltip"), null);
  await user.tab();
  assert.match(
    screen.getByRole("tooltip").textContent!,
    /Posición 2 · Light Binding · Rango 1/,
  );
  await user.keyboard("{Escape}");
  const cell = screen.getByRole("button", {
    name: "Posición 1 · Lucent Singularity · Rango 1",
  });
  fireEvent.click(cell);
  assert.equal(
    cell.getAttribute("aria-describedby"),
    screen.getByRole("tooltip").id,
  );
  fireEvent.click(cell);
  assert.equal(screen.queryByRole("tooltip"), null);
  fireEvent.error(icon.querySelector("img")!);
  assert.equal(icon.querySelector("img"), null);
  assert.ok(screen.getByRole("button", { name: "Q · Light Binding" }));
});
test("skill order handles missing data, loading and section errors independently", () => {
  const rendered = view({
    ...full,
    status: "insufficient_data",
    sequence: [],
    priority: [],
    winRate: null,
    pickRate: null,
  });
  assert.ok(screen.getByText("Datos de habilidades insuficientes"));
  assert.equal(screen.queryByRole("table"), null);
  rendered.unmount();
  const pending = view(undefined, "es", true);
  assert.equal(screen.queryByRole("table"), null);
  assert.ok(screen.getByText(messages.es.common.loading));
  pending.unmount();
  view({ ...full, status: "error" });
  assert.ok(screen.getByText(messages.es.insights.unavailable));
  assert.equal(screen.queryByRole("table"), null);
});

for (const locale of ["es", "en", "pt-BR"] as const) {
  test(`skill order distinguishes an older API from unavailable historical data (${locale})`, () => {
    view(undefined, locale);
    assert.ok(screen.getByText(messages[locale].insights.skillOrderApiMissing));
    assert.ok(
      screen.getByText(messages[locale].insights.skillOrderUnavailable),
    );
    assert.equal(
      screen.queryByText(messages[locale].insights.skillOrderInsufficient),
      null,
    );
    assert.equal(screen.queryByRole("table"), null);
  });
  for (const [reason, key] of [
    ["no_observations", "skillOrderNoObservations"],
    ["missing_timeline", "skillOrderMissingTimeline"],
    ["unreconstructible_events", "skillOrderUnreconstructible"],
    ["insufficient_repeated_sequences", "skillOrderNotRepeated"],
    ["unknown_future_reason", "skillOrderMissing"],
  ] as const) {
    test(`skill order reports ${reason} in ${locale}`, () => {
      view(
        { ...full, status: "insufficient_data", reason, sequence: [] },
        locale,
      );
      assert.ok(screen.getByText(messages[locale].insights[key]));
      assert.equal(
        screen.queryByText(messages[locale].insights.skillOrderApiMissing),
        null,
      );
      assert.equal(screen.queryByRole("table"), null);
    });
  }
}
