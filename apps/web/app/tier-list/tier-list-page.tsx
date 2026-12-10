"use client";
import { useEffect, useState } from "react";
import { useTranslations, useLocale } from "next-intl";
import { SiteHeader } from "@/src/site-header";
import { ChampionIcon } from "@/src/champion-icon";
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
  sampleStatus: string;
};
export type TierReport = {
  context: {
    role: string;
    patch: string | null;
    queueId: number | null;
    region: string | null;
    generatedAt: string;
    minimumGames: number;
    availablePatches: string[];
    availableQueues: number[];
    availableRegions: string[];
  };
  summary: {
    totalChampionRoleEntries: number;
    visibleEntries: number;
    hiddenZeroWinEntries: number;
    eligibleEntries: number;
    provisionalEntries: number;
    distinctMatches: number;
  };
  champions: TierChampion[];
};
const roles = ["ALL", "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"] as const;
const tiers = ["S+", "S", "A", "B", "C", "D"];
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

  const requestKey = JSON.stringify(
    Object.fromEntries(
      Object.entries(filters).filter(([key]) => key !== "search"),
    ),
  );
  useEffect(() => {
    const currentFilters = JSON.parse(requestKey) as Record<string, string>;
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 15000);
    const params = new URLSearchParams();
    for (const key of [
      "role",
      "patch",
      "queueId",
      "region",
      "minimumGames",
      "includeZeroWins",
      "sortBy",
    ])
      if (currentFilters[key]) params.set(key, currentFilters[key]);
    const url = new URLSearchParams(params);
    const search = new URLSearchParams(window.location.search).get("search");
    if (search) url.set("search", search);
    window.history.replaceState(
      null,
      "",
      `${window.location.pathname}${url.size ? `?${url}` : ""}`,
    );

    fetch(`/api/v1/champions/tier-list?${params}`, {
      signal: controller.signal,
    })
      .then(async (response) => {
        if (!response.ok) throw new Error(String(response.status));
        const result = (await response.json()) as TierReport;
        if (!controller.signal.aborted) setData(result);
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
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => {
      clearTimeout(timeout);
      controller.abort(new Error("cleanup"));
    };
  }, [requestKey, retry]);
  function update(key: string, value: string) {
    if (filters[key] === value) return;
    if (key !== "search") {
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
            <div
              className="tier-role-selector"
              role="group"
              aria-label={t("position")}
            >
              {roles.map((role) => (
                <Button
                  key={role}
                  variant={
                    (filters.role ?? "ALL") === role ? "primary" : "ghost"
                  }
                  aria-pressed={(filters.role ?? "ALL") === role}
                  onClick={() => update("role", role)}
                >
                  {t(`roles.${role}`)}
                </Button>
              ))}
            </div>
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
              <label>
                {t("sort")}
                <select
                  value={filters.sortBy ?? "wilson"}
                  onChange={(e) => update("sortBy", e.target.value)}
                >
                  <option value="wilson">{t("wilson")}</option>
                  <option value="winRate">{t("winRate")}</option>
                </select>
              </label>
              <label>
                {t("minimum")}
                <input
                  key={
                    filters.minimumGames ??
                    data?.context.minimumGames ??
                    "default"
                  }
                  type="number"
                  min="1"
                  max="1000000"
                  defaultValue={
                    filters.minimumGames ?? data?.context.minimumGames ?? 30
                  }
                  onBlur={(e) => {
                    if (e.currentTarget.validity.valid && e.target.value)
                      update("minimumGames", e.target.value);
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
                          {q}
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
              <label className="tier-checkbox">
                <input
                  type="checkbox"
                  checked={filters.includeZeroWins === "true"}
                  onChange={(e) =>
                    update("includeZeroWins", String(e.target.checked))
                  }
                />
                {t("zeroWins")}
              </label>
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
                    label={t("analyzed")}
                    value={data.summary.totalChampionRoleEntries}
                  />
                  <StatCard
                    label={t("matches")}
                    value={data.summary.distinctMatches}
                  />
                  <StatCard
                    label={t("position")}
                    value={roleLabel(data.context.role)}
                  />
                  <StatCard
                    label={t("patch")}
                    value={data.context.patch ?? t("unknownPatch")}
                  />
                </div>
                <p className="tier-context">
                  {t("context", {
                    patch: data.context.patch ?? t("unknownPatch"),
                    queue: data.context.queueId ?? "?",
                  })}{" "}
                  ·{" "}
                  {t("asOf", {
                    date: new Date(data.context.generatedAt).toLocaleString(
                      locale,
                    ),
                  })}
                </p>
                <p role="status">
                  {t(
                    filters.includeZeroWins === "true"
                      ? "unfiltered"
                      : "hidden",
                    { count: data.summary.hiddenZeroWinEntries },
                  )}{" "}
                  {t("provisional", {
                    count: data.summary.provisionalEntries,
                    minimum: data.context.minimumGames,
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
                <div className="tier-sections">
                  {tiers.map((tier, index) => {
                    const rows = entries.filter((x) => x.tier === tier);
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
                                <span className={`tier-emblem tier-${index}`}>
                                  {c.tier}
                                </span>
                                <ChampionIcon
                                  championId={c.championId}
                                  championName={c.championName}
                                />
                                <strong className="tier-name">
                                  {c.championName}
                                  <small>
                                    {roleLabel(c.role)}{" "}
                                    <span className="tier-mobile-sample">
                                      {t(
                                        c.sampleStatus === "PROVISIONAL"
                                          ? "provisionalLabel"
                                          : "eligible",
                                      )}
                                    </span>
                                  </small>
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
                                <strong className="tier-winrate">
                                  {percent(c.winRate)}
                                  <small>{t("winRate")}</small>
                                </strong>
                                <span className="tier-wilson">
                                  {percent(c.wilsonLower95)}
                                  <small title={t("wilson")}>
                                    {t("wilsonShort")}
                                  </small>
                                </span>
                                <Badge
                                  variant={
                                    c.sampleStatus === "PROVISIONAL"
                                      ? "warning"
                                      : "info"
                                  }
                                >
                                  {t(
                                    c.sampleStatus === "PROVISIONAL"
                                      ? "provisionalLabel"
                                      : "eligible",
                                  )}
                                </Badge>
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
