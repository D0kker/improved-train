"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { ChampionIcon } from "./champion-icon";
import { championInsightsHref } from "./champion-insights-navigation";
import { LoadoutTooltipButton } from "./champion-loadout-view";
import { Card, SectionHeader } from "./design-system";

const roles = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"] as const;
type Context = {
  championId: number;
  role: string;
  patch: string | null;
  queueId: number | null;
  region: string | null;
};
type Evidence = {
  games: number;
  wins: number;
  losses: number;
  winRate: number;
  baseWinRate: number;
  referenceWinRate: number;
  allyBaseWinRate: number | null;
  expectedWinRate: number | null;
  differencePoints: number;
  regularizedDifferencePoints: number;
  wilsonLower95: number;
  wilsonUpper95: number;
  additionalGamesToMinimum: number;
  support: "favorable" | "even" | "unfavorable" | "insufficient";
};
export type Relation = {
  championId: number;
  championName: string;
  role: string;
  evidence: Evidence;
};
export type RelationsReport = {
  availability: "available" | "insufficient";
  methodologyVersion: string;
  favorableMatchups: Relation[];
  evenMatchups: Relation[];
  unfavorableMatchups: Relation[];
  teamSynergies: {
    role: string;
    observations: number;
    pairs: number;
    entries: Relation[];
  }[];
  coverage: {
    observations: number;
    directObservations: number;
    directCoveragePercent: number;
    rivalPairs: number;
    insufficientRivalPairs: number;
  };
};
const matchups = [
  ["favorable", "favorableMatchups"],
  ["even", "evenMatchups"],
  ["unfavorable", "unfavorableMatchups"],
] as const;
const roleIcons = {
  TOP: "top",
  JUNGLE: "jungle",
  MIDDLE: "mid",
  BOTTOM: "bottom",
  UTILITY: "support",
};

export function ChampionRelations({
  context,
  backQuery,
}: {
  context: Context;
  backQuery: string;
}) {
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const common = useTranslations("common");
  const locale = useLocale();
  const anchor = useRef<HTMLDivElement>(null);
  const [visible, setVisible] = useState(false);
  const [report, setReport] = useState<RelationsReport>();
  const [names, setNames] = useState<Record<string, string>>({});
  const [error, setError] = useState(false);
  const [retry, setRetry] = useState(0);
  const query = new URLSearchParams({
    role: context.role,
    patch: context.patch ?? "unknown",
  });
  if (context.queueId !== null) query.set("queueId", String(context.queueId));
  if (context.region) query.set("region", context.region);
  const url = `/api/v1/champions/${context.championId}/relations?${query}`;
  const hasEntries =
    !!report &&
    (matchups.some(([, key]) => report[key].length > 0) ||
      report.teamSynergies.some((group) => group.entries.length > 0));

  useEffect(() => {
    const element = anchor.current;
    if (!element) return;
    if (typeof IntersectionObserver === "undefined") {
      const timer = window.setTimeout(() => setVisible(true), 0);
      return () => window.clearTimeout(timer);
    }
    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) {
          setVisible(true);
          observer.disconnect();
        }
      },
      { rootMargin: "360px" },
    );
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    if (!visible) return;
    const controller = new AbortController();
    const timeout = window.setTimeout(
      () => controller.abort("timeout"),
      15_000,
    );
    let active = true;
    fetch(url, { signal: controller.signal })
      .then(async (response) => {
        if (!response.ok) throw new Error("relations unavailable");
        const result = (await response.json()) as RelationsReport;
        if (
          result.methodologyVersion !== "historical-relations-v1" ||
          !["available", "insufficient"].includes(result.availability)
        )
          throw new Error("unsupported relations contract");
        if (active) setReport(result);
      })
      .catch(() => {
        if (active) setError(true);
      })
      .finally(() => window.clearTimeout(timeout));
    return () => {
      active = false;
      window.clearTimeout(timeout);
      controller.abort();
    };
  }, [url, visible, retry]);

  useEffect(() => {
    if (!hasEntries) return;
    const controller = new AbortController();
    fetch(`/api/assets/champion-catalog?locale=${encodeURIComponent(locale)}`, {
      signal: controller.signal,
    })
      .then(async (response) => {
        if (!response.ok) return;
        const catalog = (await response.json()) as Record<string, string>;
        if (!controller.signal.aborted) setNames(catalog);
      })
      .catch(() => {});
    return () => controller.abort();
  }, [locale, hasEntries]);

  const percent = (value: number) =>
    (value / 100).toLocaleString(locale, {
      style: "percent",
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
  const points = (value: number) =>
    t("relationPoints", {
      points: value.toLocaleString(locale, {
        signDisplay: "exceptZero",
        minimumFractionDigits: 2,
        maximumFractionDigits: 2,
      }),
    });
  const roleLabel = (role: string) =>
    tier(`roles.${roles.find((item) => item === role) ?? "UNKNOWN"}`);
  const list = (
    entries: Relation[],
    category: "favorable" | "even" | "unfavorable" | "synergy",
  ) =>
    entries.length ? (
      <ul className="relations-list">
        {entries.map(({ championId, championName, role, evidence }) => {
          const name = names[championId] ?? championName;
          const href = championInsightsHref(
            championId,
            role,
            context,
            Object.fromEntries(new URLSearchParams(backQuery)),
          );
          const returnQuery = new URLSearchParams({
            from: String(context.championId),
            fromRole: context.role,
          });
          const tooltip = [
            t("games", { count: evidence.games }),
            t("record", { wins: evidence.wins, losses: evidence.losses }),
            t("relationBase", { base: percent(evidence.baseWinRate) }),
            t("relationReference", {
              rate: percent(evidence.referenceWinRate),
            }),
            `${tier("winRate")} ${percent(evidence.winRate)} · ${points(evidence.differencePoints)}`,
            t("relationInterval", {
              low: percent(evidence.wilsonLower95),
              high: percent(evidence.wilsonUpper95),
            }),
            t("relationAdditionalGames", {
              count: evidence.additionalGamesToMinimum,
            }),
            ...(evidence.expectedWinRate !== null &&
            evidence.allyBaseWinRate !== null
              ? [
                  t("relationExpected", {
                    rate: percent(evidence.expectedWinRate),
                    ally: percent(evidence.allyBaseWinRate),
                  }),
                ]
              : []),
            t("relationMethod", {
              delta: points(evidence.regularizedDifferencePoints),
              support: t(`relationSupport.${evidence.support}`),
            }),
          ].join("\n");
          return (
            <li
              key={championId}
              className={`relation-row relation-${category}`}
            >
              <Link
                href={`${href}&${returnQuery}`}
                className="relation-champion"
                aria-label={name}
              >
                <ChampionIcon championId={championId} championName={name} />
                <span>{name}</span>
              </Link>
              <LoadoutTooltipButton
                name={t("relationDetails", { name })}
                className="relation-metrics"
                description={tooltip}
              >
                <span>{percent(evidence.winRate)}</span>
                <strong>
                  {points(
                    category === "synergy"
                      ? evidence.regularizedDifferencePoints
                      : evidence.differencePoints,
                  )}
                </strong>
              </LoadoutTooltipButton>
            </li>
          );
        })}
      </ul>
    ) : (
      <p className="relation-empty">{t("relationsInsufficient")}</p>
    );

  const featured =
    context.role === "BOTTOM"
      ? "UTILITY"
      : context.role === "UTILITY"
        ? "BOTTOM"
        : null;
  return (
    <div ref={anchor} className="champion-relations">
      <section aria-labelledby="historical-matchups">
        <h2 id="historical-matchups">{t("matchups")}</h2>
        {!report && (
          <p role="status" className="relation-empty">
            {t(error ? "relationsUnavailable" : "relationsLoading")}
          </p>
        )}
        {error && (
          <button
            className="ui-button"
            onClick={() => {
              setError(false);
              setRetry((attempt) => attempt + 1);
            }}
          >
            {common("retry")}
          </button>
        )}
        {report && (
          <div className="relations-grid relations-matchups">
            {matchups.map(([category, key]) => (
              <Card
                key={category}
                className={`relation-card relation-${category}`}
              >
                <SectionHeader title={t(category)} />
                {list(report[key], category)}
              </Card>
            ))}
          </div>
        )}
      </section>
      {report && (
        <>
          <section aria-labelledby="historical-synergies">
            <h2 id="historical-synergies">{t("teamSynergies")}</h2>
            <div className="relations-grid relations-synergies">
              {report.teamSynergies.map((group) => (
                <Card
                  key={group.role}
                  className={`relation-card${group.role === featured ? " relation-featured" : ""}`}
                >
                  <h3>
                    {/* eslint-disable-next-line @next/next/no-img-element */}
                    <img
                      width={18}
                      height={18}
                      alt=""
                      aria-hidden="true"
                      src={`/assets/positions/${roleIcons[group.role as keyof typeof roleIcons]}.png`}
                    />{" "}
                    {roleLabel(group.role)}
                  </h3>
                  {list(group.entries, "synergy")}
                </Card>
              ))}
            </div>
          </section>
        </>
      )}
    </div>
  );
}
