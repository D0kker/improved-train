"use client";
import { useEffect, useState } from "react";
import Link from "next/link";
import { championInsightsHref } from "@/src/champion-insights-navigation";
import { useTranslations, useLocale } from "next-intl";
import { SiteHeader } from "@/src/site-header";
import { ChampionIcon } from "@/src/champion-icon";
import { queueLabel } from "@/src/format";
import {
  Badge,
  Button,
  Card,
  Container,
  EmptyState,
  LoadingState,
  SectionHeader,
  StatCard,
  StatusMessage,
} from "@/src/design-system";

export type TierChampion = {
  championId: number;
  championName: string;
  role: string;
  games: number;
  wins: number;
  losses: number;
  winRate: number;
  wilsonLower95: number;
  wilsonUpper95: number;
  tier: string;
};
export type TierReport = {
  context: {
    role: string;
    patch: string | null;
    queueId: number | null;
    region: string | null;
    generatedAt: string;
    availablePatches: string[];
    availableQueues: number[];
    availableRegions: string[];
    availableRoles?: string[];
  };
  summary: {
    totalChampionRoleEntries: number;
    visibleEntries: number;
    hiddenZeroWinEntries: number;
    hiddenBelowWilsonCutEntries: number;
    distinctMatches: number;
  };
  champions: TierChampion[];
};
const roles = ["ALL", "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"] as const;
const tiers = ["S+", "S", "A", "B", "C", "D"];
const sortOptions = [
  ["rank", "sortRank"],
  ["name", "sortChampion"],
  ["role", "sortRole"],
  ["tier", "sortTier"],
  ["winRate", "sortWinRate"],
  ["wilson", "sortWilson"],
  ["games", "sortGames"],
] as const;
export function TierListPage({
  initialFilters = {},
}: {
  initialFilters?: Record<string, string>;
}) {
  const t = useTranslations("tierList");
  const common = useTranslations("common");
  const locale = useLocale();
  const [filters, setFilters] =
    useState<Record<string, string>>(initialFilters);
  const [data, setData] = useState<TierReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(0);
  const [retry, setRetry] = useState(0);
  const [sortBy, setSortBy] = useState(
    sortOptions.some(([key]) => key === initialFilters.sort)
      ? initialFilters.sort!
      : "rank",
  );
  const [sortDirection, setSortDirection] = useState(
    initialFilters.order === "desc" ? "desc" : "asc",
  );

  const requestKey = JSON.stringify(
    Object.fromEntries(
      Object.entries(filters).filter(
        ([key]) => !["search", "view", "sort", "order"].includes(key),
      ),
    ),
  );
  useEffect(() => {
    const params = new URLSearchParams();
    for (const key of ["role", "patch", "queueId", "region", "search", "view"])
      if (filters[key]) params.set(key, filters[key]);
    params.set("sort", sortBy);
    params.set("order", sortDirection);
    window.history.replaceState(
      null,
      "",
      `${window.location.pathname}${params.size ? `?${params}` : ""}`,
    );
  }, [filters, sortBy, sortDirection]);

  useEffect(() => {
    const currentFilters = JSON.parse(requestKey) as Record<string, string>;
    const controller = new AbortController();
    let resettingRoleForRolelessContext = false;
    const timeout = setTimeout(() => controller.abort(), 15000);
    const params = new URLSearchParams();
    for (const key of ["role", "patch", "queueId", "region"])
      if (currentFilters[key]) params.set(key, currentFilters[key]);
    fetch(`/api/v1/champions/tier-list?${params}`, {
      signal: controller.signal,
    })
      .then(async (response) => {
        if (!response.ok) throw new Error(String(response.status));
        const result = (await response.json()) as TierReport;
        if (!controller.signal.aborted) {
          setData(result);
          if (
            !(result.context.availableRoles ?? []).length &&
            currentFilters.role &&
            currentFilters.role !== "ALL"
          ) {
            resettingRoleForRolelessContext = true;
            setFilters((previous) => ({ ...previous, role: "ALL" }));
          }
        }
      })
      .catch((reason) => {
        if (!controller.signal.aborted) setError(Number(reason.message) || 503);
        else if (!controller.signal.reason?.message?.includes("cleanup")) {
          setError(504);
          setLoading(false);
        }
      })
      .finally(() => {
        clearTimeout(timeout);
        if (!controller.signal.aborted && !resettingRoleForRolelessContext)
          setLoading(false);
      });
    return () => {
      clearTimeout(timeout);
      controller.abort(new Error("cleanup"));
    };
  }, [requestKey, retry]);
  function update(key: string, value: string) {
    if (filters[key] === value) return;
    if (!["search", "view", "sort", "order"].includes(key)) {
      setLoading(true);
      setError(0);
    }
    setFilters((previous) => ({ ...previous, [key]: value }));
  }
  function roleLabel(role: string) {
    return t(`roles.${roles.find((x) => x === role) ?? "UNKNOWN"}`);
  }
  const entries =
    data?.champions.filter((x) =>
      x.championName
        .toLocaleLowerCase(locale)
        .includes((filters.search ?? "").toLocaleLowerCase(locale)),
    ) ?? [];
  const viewMode = filters.view === "grid" ? "grid" : "table";
  const availableRoles = data?.context.availableRoles ?? [];
  const sortedEntries = [...entries].sort((a, b) => {
    const sign = sortDirection === "asc" ? 1 : -1;
    const comparison =
      sortBy === "winRate"
        ? a.winRate - b.winRate
        : sortBy === "wilson"
          ? a.wilsonLower95 - b.wilsonLower95
          : sortBy === "games"
            ? a.games - b.games
            : sortBy === "name"
              ? a.championName.localeCompare(b.championName, locale)
              : sortBy === "role"
                ? a.role.localeCompare(b.role)
                : sortBy === "tier"
                  ? tiers.indexOf(a.tier) - tiers.indexOf(b.tier)
                  : (data?.champions.indexOf(a) ?? 0) -
                    (data?.champions.indexOf(b) ?? 0);
    return (
      sign * comparison ||
      a.championId - b.championId ||
      a.role.localeCompare(b.role)
    );
  });
  function sort(key: string) {
    const nextDirection =
      sortBy === key ? (sortDirection === "asc" ? "desc" : "asc") : "asc";
    setSortBy(key);
    setSortDirection(nextDirection);
    setFilters((previous) => ({
      ...previous,
      sort: key,
      order: nextDirection,
    }));
  }
  const percent = (value: number) =>
    `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  return (
    <>
      <SiteHeader />
      <main id="main-content" className="tier-page" tabIndex={-1}>
        <Container size="wide">
          <div className="tier-intro">
            <p className="eyebrow">Echo Intelligence</p>
            <h1>{t("title")}</h1>
            <p>{t("subtitle")}</p>
          </div>
          <Card className="tier-filters">
            {availableRoles.length > 0 && (
              <div
                className="tier-role-selector"
                role="group"
                aria-label={t("position")}
              >
                {[
                  "ALL",
                  ...roles.filter(
                    (role) => role !== "ALL" && availableRoles.includes(role),
                  ),
                ].map((role) => (
                  <Button
                    key={role}
                    variant={
                      (filters.role ?? "ALL") === role ? "primary" : "ghost"
                    }
                    aria-pressed={(filters.role ?? "ALL") === role}
                    onClick={() => update("role", role)}
                  >
                    {t(`roles.${role}` as `roles.${(typeof roles)[number]}`)}
                  </Button>
                ))}
              </div>
            )}
            <div className="tier-controls">
              <label>
                {t("search")}
                <input
                  type="search"
                  value={filters.search ?? ""}
                  onChange={(e) => {
                    update("search", e.target.value);
                    const p = new URLSearchParams(window.location.search);
                    if (e.target.value) p.set("search", e.target.value);
                    else p.delete("search");
                    window.history.replaceState(null, "", `?${p}`);
                  }}
                />
              </label>
              {data && (
                <>
                  <label>
                    {t("patch")}
                    <select
                      value={filters.patch ?? data.context.patch ?? "unknown"}
                      onChange={(e) => update("patch", e.target.value)}
                    >
                      {data.context.availablePatches.map((p) => (
                        <option key={p} value={p}>
                          {p === "unknown" ? t("unknownPatch") : p}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    {t("queue")}
                    <select
                      value={
                        filters.queueId ?? String(data.context.queueId ?? "")
                      }
                      onChange={(e) => update("queueId", e.target.value)}
                    >
                      {data.context.availableQueues.map((q) => (
                        <option key={q} value={q}>
                          {queueLabel(q, locale)}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    {common("region")}
                    <select
                      value={filters.region ?? ""}
                      onChange={(e) => update("region", e.target.value)}
                    >
                      <option value="">{t("roles.ALL")}</option>
                      {data.context.availableRegions.map((r) => (
                        <option key={r}>{r}</option>
                      ))}
                    </select>
                  </label>
                </>
              )}
            </div>
          </Card>
          {loading && !error ? (
            <LoadingState message={common("loading")} />
          ) : error ? (
            <StatusMessage
              variant="error"
              title={t(
                error === 504
                  ? "timeout"
                  : error === 400
                    ? "badFilters"
                    : "error",
              )}
            >
              <Button
                onClick={() => {
                  setLoading(true);
                  setError(0);
                  setRetry((x) => x + 1);
                }}
              >
                {common("retry")}
              </Button>
            </StatusMessage>
          ) : (
            data && (
              <>
                <div className="tier-stats">
                  <StatCard
                    label={t("visible")}
                    value={data.summary.visibleEntries}
                  />
                  <StatCard
                    label={t("hiddenWilson", {
                      count: data.summary.hiddenBelowWilsonCutEntries ?? 0,
                    })}
                    value={data.summary.hiddenBelowWilsonCutEntries ?? 0}
                  />
                  <StatCard
                    label={t("matches")}
                    value={data.summary.distinctMatches}
                  />
                </div>
                <p className="tier-context">
                  {t("context", {
                    patch: data.context.patch ?? t("unknownPatch"),
                    queue: queueLabel(data.context.queueId, locale),
                    role: roleLabel(data.context.role),
                    region: data.context.region ?? "—",
                  })}{" "}
                  ·{" "}
                  {t("asOf", {
                    date: new Date(data.context.generatedAt).toLocaleString(
                      locale,
                    ),
                  })}
                </p>
                <p role="status">
                  {t("cutExplanation", {
                    count: data.summary.hiddenBelowWilsonCutEntries ?? 0,
                  })}
                </p>
                {!data.summary.totalChampionRoleEntries && (
                  <EmptyState
                    title={t("noData")}
                    description={t("noDataDescription")}
                  />
                )}
                {!!data.summary.totalChampionRoleEntries && !entries.length && (
                  <EmptyState
                    title={t("noResults")}
                    description={t("noResultsDescription")}
                  />
                )}
                <div
                  className="tier-view-switch"
                  role="group"
                  aria-label={t("viewLabel")}
                >
                  <Button
                    variant={viewMode === "table" ? "primary" : "ghost"}
                    aria-pressed={viewMode === "table"}
                    onClick={() => update("view", "table")}
                  >
                    {t("tableView")}
                  </Button>
                  <Button
                    variant={viewMode === "grid" ? "primary" : "ghost"}
                    aria-pressed={viewMode === "grid"}
                    onClick={() => update("view", "grid")}
                  >
                    {t("gridView")}
                  </Button>
                  <label className="tier-sort-control">
                    {t("sortBy")}
                    <select
                      value={sortBy}
                      onChange={(event) => {
                        const key = event.target.value;
                        setSortBy(key);
                        setFilters((previous) => ({ ...previous, sort: key }));
                      }}
                    >
                      {sortOptions.map(([key, message]) => (
                        <option key={key} value={key}>
                          {t(message)}
                        </option>
                      ))}
                    </select>
                  </label>
                </div>
                {viewMode === "table" ? (
                  <div
                    className="tier-table-scroll"
                    role="region"
                    aria-label={t("tableLabel")}
                    tabIndex={0}
                  >
                    <table className="tier-table">
                      <thead>
                        <tr>
                          {[
                            "rank",
                            "name",
                            "role",
                            "tier",
                            "winRate",
                            "wilson",
                            "games",
                          ].map((key) => (
                            <th
                              key={key}
                              scope="col"
                              aria-sort={
                                sortBy === key
                                  ? sortDirection === "asc"
                                    ? "ascending"
                                    : "descending"
                                  : "none"
                              }
                            >
                              <button type="button" onClick={() => sort(key)}>
                                {key === "rank"
                                  ? t("rank")
                                  : key === "name"
                                    ? t("champion")
                                    : key === "role"
                                      ? t("position")
                                      : key === "tier"
                                        ? t("tier")
                                        : key === "winRate"
                                          ? t("winRate")
                                          : key === "wilson"
                                            ? t("tierScore")
                                            : t("gamesColumn")}
                              </button>
                            </th>
                          ))}
                        </tr>
                      </thead>
                      <tbody>
                        {sortedEntries.map((c, index) => (
                          <tr key={`${c.championId}:${c.role}`}>
                            <td>{index + 1}</td>
                            <td>
                              <span className="tier-table-champion">
                                <ChampionIcon
                                  championId={c.championId}
                                  championName={c.championName}
                                />
                                <Link
                                  href={championInsightsHref(
                                    c.championId,
                                    c.role,
                                    data.context,
                                    filters,
                                  )}
                                  aria-label={t("viewInsights", {
                                    champion: c.championName,
                                    role: roleLabel(c.role),
                                  })}
                                >
                                  {c.championName}
                                </Link>
                              </span>
                            </td>
                            <td>{roleLabel(c.role)}</td>
                            <td>
                              <span
                                className={`tier-emblem tier-${Math.max(0, tiers.indexOf(c.tier))}`}
                              >
                                {c.tier}
                              </span>
                            </td>
                            <td
                              className="tier-winrate"
                              title={t("winRateHelp")}
                            >
                              {percent(c.winRate)}
                              <span className="sr-only">
                                {t("winRateHelp")}
                              </span>
                            </td>
                            <td
                              className="tier-wilson"
                              title={t("tierScoreHelp")}
                            >
                              {percent(c.wilsonLower95)}
                              <span className="sr-only">
                                {t("tierScoreHelp")}
                              </span>
                            </td>
                            <td>{c.games.toLocaleString(locale)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                ) : (
                  <div className="tier-sections">
                    {tiers.map((tier, index) => {
                      const rows = sortedEntries.filter((x) => x.tier === tier);
                      return (
                        <Card key={tier} className="tier-section">
                          <SectionHeader
                            title={
                              <>
                                <span className={`tier-emblem tier-${index}`}>
                                  {tier}
                                </span>{" "}
                                {t(
                                  (
                                    [
                                      "tiers.t0",
                                      "tiers.t1",
                                      "tiers.t2",
                                      "tiers.t3",
                                      "tiers.t4",
                                      "tiers.t5",
                                    ] as const
                                  )[index],
                                )}
                              </>
                            }
                            action={<Badge>{rows.length}</Badge>}
                          />
                          {rows.length ? (
                            <ul className="tier-rows">
                              {rows.map((c) => (
                                <li
                                  key={`${c.championId}:${c.role}`}
                                  className="tier-row"
                                >
                                  <ChampionIcon
                                    championId={c.championId}
                                    championName={c.championName}
                                  />
                                  <strong className="tier-name">
                                    <Link
                                      href={championInsightsHref(
                                        c.championId,
                                        c.role,
                                        data.context,
                                        filters,
                                      )}
                                      aria-label={t("viewInsights", {
                                        champion: c.championName,
                                        role: roleLabel(c.role),
                                      })}
                                    >
                                      {c.championName}
                                    </Link>
                                    <small>{roleLabel(c.role)} </small>
                                  </strong>
                                  <span className="tier-games">
                                    {t("games", { count: c.games })}
                                    <small>
                                      {t("results", {
                                        wins: c.wins,
                                        losses: c.losses,
                                      })}
                                    </small>
                                  </span>
                                  <strong
                                    className="tier-winrate"
                                    title={t("winRateHelp")}
                                  >
                                    {percent(c.winRate)}
                                    <small>{t("winRate")}</small>
                                    <span className="sr-only">
                                      {t("winRateHelp")}
                                    </span>
                                  </strong>
                                  <strong className="tier-wilson">
                                    {percent(c.wilsonLower95)}
                                    <small>{t("tierScore")}</small>
                                    <span className="sr-only">
                                      {t("tierScoreHelp")}
                                    </span>
                                  </strong>
                                  <Link
                                    className="tier-insights-link"
                                    href={championInsightsHref(
                                      c.championId,
                                      c.role,
                                      data.context,
                                      filters,
                                    )}
                                    aria-label={t("viewInsights", {
                                      champion: c.championName,
                                      role: roleLabel(c.role),
                                    })}
                                  >
                                    <span aria-hidden="true">›</span>
                                  </Link>
                                </li>
                              ))}
                            </ul>
                          ) : (
                            <p className="tier-empty">{t("emptyTier")}</p>
                          )}
                        </Card>
                      );
                    })}
                  </div>
                )}
              </>
            )
          )}
          <details className="tier-education">
            <summary>{t("whatWilson")}</summary>
            <p>{t("wilsonHelp")}</p>
            <p>{t("tierHelp")}</p>
          </details>
        </Container>
      </main>
    </>
  );
}
