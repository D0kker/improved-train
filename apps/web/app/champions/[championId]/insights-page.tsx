"use client";
import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { SiteHeader } from "@/src/site-header";
import { ChampionIcon } from "@/src/champion-icon";
import {
  ChampionEquipment,
  type ChampionEquipmentReport,
} from "@/src/champion-equipment";
import {
  ChampionAbilities,
  ChampionRunes,
  LoadoutTooltips,
  useLoadoutResource,
} from "@/src/champion-loadout-view";
import type {
  Ability,
  RuneCatalog,
  RuneConfiguration,
} from "@/src/champion-loadout";
import {
  ChampionSkillOrder,
  type SkillOrderSection,
} from "@/src/champion-skill-order";
import { ChampionSummonerSpells } from "@/src/champion-summoner-spells";
import { ChampionRelations } from "@/src/champion-relations";
import {
  championInsightsHref,
  tierListReturnHref,
} from "@/src/champion-insights-navigation";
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

type Results = {
  games: number;
  wins: number;
  losses: number;
  winRate: number;
  wilsonLower95: number;
  wilsonUpper95: number;
};
type Section<T> = {
  status: string;
  coverage: {
    observations: number;
    totalObservations: number;
    groups: number;
    complete: boolean;
  };
  entries: T[];
};
type FilterContextOption = {
  patch: string | null;
  queueId: number | null;
  region: string | null;
  observations: number;
  hasLaneRoles: boolean;
  roles: { role: string; observations: number }[];
};
type FilterOptions = { championId: number; contexts: FilterContextOption[] };
export type InsightsReport = ChampionEquipmentReport & {
  skillOrder?: SkillOrderSection;
  pickRate: number | null;
  roleRate: number | null;
  averageKda: number | null;
  medianDurationSeconds: number | null;
  summonerSpells: {
    firstSpellId: number;
    secondSpellId: number;
    pickRate: number;
    winRate: number;
  }[];
  context: {
    championId: number;
    role: string;
    patch: string | null;
    queueId: number | null;
    region: string | null;
    generatedAt: string;
  };
  summary: Results & {
    championId: number;
    championName: string;
    role: string;
    tier: string;
  };
  distinctMatches: number;
  runes: Section<{
    configuration: RuneConfiguration;
    results: Results;
  }>;
  items: Section<{ itemId: number; kind: string; results: Results }>;
  matchups: Section<{
    championId: number;
    championName: string;
    role: string;
    results: Results;
    lossRate: number;
  }>;
};
function RuneMetrics({ results }: { results: Results }) {
  const tier = useTranslations("tierList");
  const t = useTranslations("insights");
  const locale = useLocale();
  const percent = (value: number) =>
    `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  return (
    <div className="rune-metrics">
      <div className="tier-winrate">
        <strong>{percent(results.winRate)}</strong>
        <small>{tier("winRate")}</small>
      </div>
      <div className="tier-wilson">
        <strong>{percent(results.wilsonLower95)}</strong>
        <small>{t("score")}</small>
      </div>
    </div>
  );
}
function SectionContent({
  section,
  children,
  empty,
  loading,
  error,
}: {
  section: Section<unknown> | undefined;
  children: React.ReactNode;
  empty: string;
  loading: boolean;
  error?: number;
}) {
  const t = useTranslations("insights");
  const common = useTranslations("common");
  if (loading) return <LoadingState message={common("loading")} />;
  if (error)
    return (
      <StatusMessage variant="error" title={t("error")}>
        <p>{t("unavailable")}</p>
      </StatusMessage>
    );
  return (
    <>
      <p className="insights-coverage">
        {t("coverage", {
          observed: section?.coverage.observations ?? 0,
          total: section?.coverage.totalObservations ?? 0,
        })}
      </p>
      {section?.entries.length ? (
        children
      ) : (
        <EmptyState title={empty} description={t("missing")} />
      )}
    </>
  );
}
export function ChampionInsightsPage({
  championId,
  filters,
  backHref,
}: {
  championId: string;
  filters: Record<string, string>;
  backHref: string;
}) {
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const common = useTranslations("common");
  const locale = useLocale();
  const [activeFilters, setActiveFilters] = useState(filters);
  const [retry, setRetry] = useState(0);
  const params = new URLSearchParams();
  for (const key of ["role", "patch", "queueId", "region"])
    if (activeFilters[key]) params.set(key, activeFilters[key]);
  const query = params.toString();
  const backQuery = activeFilters.back ?? backHref.split("?")[1] ?? "";
  const requestKey = `${championId}?${query}:${retry}`;
  const [filterState, setFilterState] = useState<{
    championId: number;
    options?: FilterOptions;
    error?: boolean;
  }>({ championId: -1 });
  const [state, setState] = useState<{
    key: string;
    report?: InsightsReport;
    error?: number;
  }>({ key: "" });
  const current = state.key === requestKey ? state : undefined;
  const report = current?.report;
  const error = current?.error;
  const loading = !report && !error;
  const filterOptions =
    filterState.championId === Number(championId)
      ? filterState.options
      : undefined;
  const matchingContexts = useMemo(() => {
    if (!filterOptions) return [];
    const patch = report?.context.patch ?? activeFilters.patch ?? "unknown";
    const queue = String(
      report?.context.queueId ?? activeFilters.queueId ?? "",
    );
    const region = report?.context.region ?? activeFilters.region ?? "";
    return filterOptions.contexts.filter(
      (context) =>
        (context.patch ?? "unknown") === patch &&
        String(context.queueId ?? "") === queue &&
        (!region || context.region === region),
    );
  }, [
    activeFilters.patch,
    activeFilters.queueId,
    activeFilters.region,
    filterOptions,
    report?.context.patch,
    report?.context.queueId,
    report?.context.region,
  ]);
  const rolesForContext = useMemo(() => {
    const counts = new Map<string, number>();
    for (const context of matchingContexts)
      for (const option of context.roles)
        counts.set(
          option.role,
          (counts.get(option.role) ?? 0) + option.observations,
        );
    const laneRoles = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"].filter(
      (role) => counts.has(role),
    );
    return laneRoles.length ? ["ALL", ...laneRoles] : [];
  }, [matchingContexts]);
  const rolelessMode =
    !!filterOptions &&
    matchingContexts.length > 0 &&
    !matchingContexts.some((context) => context.hasLaneRoles);
  const noChampionRoleObservations =
    !!filterOptions &&
    matchingContexts.length > 0 &&
    rolesForContext.length === 0 &&
    !rolelessMode;
  const abilities = useLoadoutResource<(Ability | null)[]>(
    report?.context.patch,
    locale,
    report?.summary.championId,
  );
  const runeCatalog = useLoadoutResource<RuneCatalog>(
    report?.context.patch,
    locale,
  );
  useEffect(() => {
    let active = true;
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 15000);
    fetch(
      `/api/v1/champions/${encodeURIComponent(championId)}/insights?${query}`,
      { signal: controller.signal },
    )
      .then(async (response) => {
        if (!response.ok) throw new Error(String(response.status));
        const result = (await response.json()) as InsightsReport;
        if (active) setState({ key: requestKey, report: result });
      })
      .catch((reason) => {
        if (active)
          setState({
            key: requestKey,
            error: controller.signal.aborted
              ? 504
              : Number(reason.message) || 503,
          });
      })
      .finally(() => clearTimeout(timeout));
    return () => {
      active = false;
      clearTimeout(timeout);
      controller.abort();
    };
  }, [championId, query, requestKey]);
  useEffect(() => {
    let active = true;
    const controller = new AbortController();
    fetch(
      `/api/v1/champions/${encodeURIComponent(championId)}/insight-filters`,
      {
        signal: controller.signal,
      },
    )
      .then(async (response) => {
        if (!response.ok) throw new Error(String(response.status));
        const result = (await response.json()) as FilterOptions;
        if (active)
          setFilterState({ championId: Number(championId), options: result });
      })
      .catch(() => {
        if (active)
          setFilterState({ championId: Number(championId), error: true });
      });
    return () => {
      active = false;
      controller.abort();
    };
  }, [championId, retry]);
  useEffect(() => {
    const restoreFilters = () => {
      setActiveFilters(
        Object.fromEntries(new URLSearchParams(window.location.search)),
      );
    };
    window.addEventListener("popstate", restoreFilters);
    return () => window.removeEventListener("popstate", restoreFilters);
  }, []);

  function filterCandidates(field: "patch" | "queueId" | "region") {
    if (!filterOptions) return [] as FilterContextOption[];
    const patch = report?.context.patch ?? activeFilters.patch ?? "unknown";
    const queue = String(
      report?.context.queueId ?? activeFilters.queueId ?? "",
    );
    const region = report?.context.region ?? activeFilters.region ?? "";
    return filterOptions.contexts.filter((context) =>
      field === "patch"
        ? String(context.queueId ?? "") === queue &&
          (!region || context.region === region)
        : field === "queueId"
          ? (context.patch ?? "unknown") === patch &&
            (!region || context.region === region)
          : (context.patch ?? "unknown") === patch &&
            String(context.queueId ?? "") === queue,
    );
  }
  function updateInsightFilter(
    field: "patch" | "queueId" | "region" | "role",
    value: string,
  ) {
    const context = report?.context;
    if (!context || !filterOptions) return;
    const nextPatch = field === "patch" ? value : (context.patch ?? "unknown");
    const nextQueue =
      field === "queueId" ? value : String(context.queueId ?? "");
    const nextRegion = field === "region" ? value : (context.region ?? "");
    const compatible = filterOptions.contexts.filter(
      (item) =>
        (item.patch ?? "unknown") === nextPatch &&
        String(item.queueId ?? "") === nextQueue &&
        (!nextRegion || item.region === nextRegion),
    );
    const laneRoles = [
      ...new Set(
        compatible.flatMap((item) => item.roles.map((role) => role.role)),
      ),
    ].filter((role) =>
      ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"].includes(role),
    );
    const availableRoles = laneRoles.length ? ["ALL", ...laneRoles] : [];
    const nextRole =
      field === "role"
        ? value
        : availableRoles.includes(context.role)
          ? context.role
          : (laneRoles[0] ?? "UNKNOWN");
    const next: Record<string, string> = {
      ...activeFilters,
      role: nextRole,
      patch: nextPatch,
    };
    if (nextQueue) next.queueId = nextQueue;
    else delete next.queueId;
    if (nextRegion) next.region = nextRegion;
    else delete next.region;
    const returnParams = new URLSearchParams(
      activeFilters.back ??
        backHref.split("?")[1] ??
        new URLSearchParams(activeFilters).toString(),
    );
    returnParams.set("role", nextRole === "UNKNOWN" ? "ALL" : nextRole);
    returnParams.set("patch", nextPatch);
    if (nextQueue) returnParams.set("queueId", nextQueue);
    else returnParams.delete("queueId");
    if (nextRegion) returnParams.set("region", nextRegion);
    else returnParams.delete("region");
    const safeReturn = tierListReturnHref(returnParams.toString());
    const safeBack = new URL(
      safeReturn,
      window.location.origin,
    ).searchParams.toString();
    if (safeBack) next.back = safeBack;
    else delete next.back;
    const nextParams = new URLSearchParams(window.location.search);
    for (const key of ["role", "patch", "queueId", "region", "back"])
      nextParams.delete(key);
    nextParams.set("role", nextRole);
    if (nextPatch) nextParams.set("patch", nextPatch);
    if (nextQueue) nextParams.set("queueId", nextQueue);
    if (nextRegion) nextParams.set("region", nextRegion);
    if (safeBack) nextParams.set("back", safeBack);
    window.history.pushState(
      null,
      "",
      `${window.location.pathname}?${nextParams}`,
    );
    setActiveFilters(next);
  }
  function percent(value: number | null | undefined) {
    if (value === null || value === undefined || !Number.isFinite(value))
      return "—";
    return `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  }
  function duration(value: number | null) {
    if (value === null || !Number.isFinite(value)) return "—";
    return t("durationValue", {
      minutes: Math.floor(value / 60),
      seconds: String(value % 60).padStart(2, "0"),
    });
  }
  function roleLabel(role: string) {
    return tier(
      `roles.${(["ALL", "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY", "UNKNOWN"] as const).find((x) => x === role) ?? "UNKNOWN"}`,
    );
  }

  return (
    <LoadoutTooltips key={`${requestKey}:${locale}`}>
      <SiteHeader />
      <main id="main-content" className="tier-page insights-page" tabIndex={-1}>
        <Container size="wide">
          <Link
            href={activeFilters.back ? tierListReturnHref(backQuery) : backHref}
            className="insights-back"
          >
            ← {t("back")}
          </Link>
          {report &&
            /^[1-9]\d{0,4}$/.test(activeFilters.from ?? "") &&
            /^(TOP|JUNGLE|MIDDLE|BOTTOM|UTILITY)$/.test(
              activeFilters.fromRole ?? "",
            ) && (
              <Link
                className="insights-back relations-back"
                href={championInsightsHref(
                  Number(activeFilters.from),
                  activeFilters.fromRole,
                  report.context,
                  Object.fromEntries(new URLSearchParams(backQuery)),
                )}
              >
                ← {t("backToChampion")}
              </Link>
            )}
          <Card className="insights-navigation-panel">
            {filterOptions ? (
              <div className="insights-filter-grid">
                <label>
                  <span>{t("filterPatch")}</span>
                  <select
                    value={
                      report?.context.patch ?? activeFilters.patch ?? "unknown"
                    }
                    onChange={(event) =>
                      updateInsightFilter("patch", event.target.value)
                    }
                    disabled={!report || filterCandidates("patch").length === 0}
                  >
                    {[
                      ...new Set(
                        filterCandidates("patch").map(
                          (item) => item.patch ?? "unknown",
                        ),
                      ),
                    ].map((patch) => (
                      <option key={patch} value={patch}>
                        {patch === "unknown" ? tier("unknownPatch") : patch}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  <span>{t("filterQueue")}</span>
                  <select
                    value={String(
                      report?.context.queueId ?? activeFilters.queueId ?? "",
                    )}
                    onChange={(event) =>
                      updateInsightFilter("queueId", event.target.value)
                    }
                    disabled={
                      !report || filterCandidates("queueId").length === 0
                    }
                  >
                    {[
                      ...new Set(
                        filterCandidates("queueId").map((item) =>
                          String(item.queueId ?? ""),
                        ),
                      ),
                    ]
                      .filter(Boolean)
                      .map((queue) => (
                        <option key={queue} value={queue}>
                          {queueLabel(Number(queue), locale)}
                        </option>
                      ))}
                  </select>
                </label>
                <label>
                  <span>{t("filterRegion")}</span>
                  <select
                    value={report?.context.region ?? activeFilters.region ?? ""}
                    onChange={(event) =>
                      updateInsightFilter("region", event.target.value)
                    }
                    disabled={
                      !report || filterCandidates("region").length === 0
                    }
                  >
                    <option value="">{t("allRegions")}</option>
                    {[
                      ...new Set(
                        filterCandidates("region").map(
                          (item) => item.region ?? "",
                        ),
                      ),
                    ]
                      .filter(Boolean)
                      .map((region) => (
                        <option key={region} value={region}>
                          {region.toUpperCase()}
                        </option>
                      ))}
                  </select>
                </label>
                {rolesForContext.length > 0 ? (
                  <label>
                    <span>{t("filterRole")}</span>
                    <select
                      value={
                        rolesForContext.includes(
                          report?.context.role ?? activeFilters.role ?? "",
                        )
                          ? (report?.context.role ?? activeFilters.role)
                          : rolesForContext[0]
                      }
                      onChange={(event) =>
                        updateInsightFilter("role", event.target.value)
                      }
                    >
                      {rolesForContext.map((role) => (
                        <option key={role} value={role}>
                          {roleLabel(role)}
                        </option>
                      ))}
                    </select>
                  </label>
                ) : (
                  <p className="insights-filter-state" role="status">
                    {rolelessMode
                      ? t("noLineRoles")
                      : noChampionRoleObservations
                        ? t("noRoleObservations")
                        : t("noFilterContext")}
                  </p>
                )}
              </div>
            ) : filterState.error ? (
              <StatusMessage variant="error" title={t("filtersUnavailable")}>
                <Button onClick={() => setRetry((count) => count + 1)}>
                  {common("retry")}
                </Button>
              </StatusMessage>
            ) : (
              <LoadingState message={t("filtersLoading")} />
            )}
            <nav
              className="insights-anchor-nav"
              aria-label={t("sectionNavigation")}
            >
              <a href="#overview">{t("overview")}</a>
              <a href="#runes">{t("runes")}</a>
              <a href="#summoner-spells">{t("summonerSpells")}</a>
              <a href="#skill-order">{t("skillOrder")}</a>
              <a href="#equipment">{t("equipmentTitle")}</a>
              <a href="#relations">{t("matchups")}</a>
            </nav>
          </Card>
          {loading ? (
            <LoadingState message={common("loading")} />
          ) : error ? (
            <StatusMessage
              variant="error"
              title={t(
                error === 400 ? "invalid" : error === 504 ? "timeout" : "error",
              )}
            >
              <Button onClick={() => setRetry((x) => x + 1)}>
                {common("retry")}
              </Button>
            </StatusMessage>
          ) : (
            report && (
              <Card
                id="overview"
                className="insights-header insights-anchor-target"
              >
                <div className="insights-header-top">
                  <div className="insights-identity">
                    <ChampionIcon
                      championId={report.summary.championId}
                      championName={report.summary.championName}
                      size={64}
                    />
                    <div>
                      <p className="eyebrow">Echo Champion Insights</p>
                      <h1>{report.summary.championName}</h1>
                      <p>
                        {!rolelessMode && (
                          <>{roleLabel(report.context.role)} · </>
                        )}
                        {t("patch", {
                          patch: report.context.patch ?? tier("unknownPatch"),
                        })}{" "}
                        · {queueLabel(report.context.queueId, locale)}
                        {report.context.region
                          ? ` · ${report.context.region}`
                          : ""}
                      </p>
                    </div>
                    <Badge>{report.summary.tier}</Badge>
                  </div>
                  <ChampionAbilities abilities={abilities} />
                </div>
                <p className="insights-coverage">
                  {tier("asOf", {
                    date: new Date(report.context.generatedAt).toLocaleString(
                      locale,
                    ),
                  })}
                </p>
                <div className="insights-kpis">
                  <StatCard
                    label={t("analyzed")}
                    value={report.distinctMatches}
                  />
                  <StatCard
                    label={t("recordTitle")}
                    value={`${report.summary.wins} / ${report.summary.losses}`}
                  />
                  <StatCard
                    className="insights-winrate"
                    label={tier("winRate")}
                    value={percent(report.summary.winRate)}
                  />
                  <StatCard
                    className="insights-score"
                    label={tier("tierScore")}
                    value={percent(report.summary.wilsonLower95)}
                  />
                  <StatCard
                    label={t("pickRate")}
                    value={percent(report.pickRate)}
                  />
                  <StatCard
                    label={t("roleRate")}
                    value={percent(report.roleRate)}
                  />
                  <StatCard
                    label={t("averageKda")}
                    value={
                      report.averageKda === null
                        ? "—"
                        : report.averageKda.toLocaleString(locale, {
                            minimumFractionDigits: 2,
                            maximumFractionDigits: 2,
                          })
                    }
                  />
                  <StatCard
                    label={t("medianDuration")}
                    value={duration(report.medianDurationSeconds)}
                  />
                </div>
                {report.summary.games === 0 && (
                  <EmptyState
                    title={t("noObservations")}
                    description={t("missing")}
                  />
                )}
              </Card>
            )
          )}
          <div className="insights-runes-layout">
            <Card id="runes" className="insights-panel insights-anchor-target">
              <SectionHeader title={t("runes")} />
              <SectionContent
                loading={loading}
                error={error}
                section={report?.runes}
                empty={t("noRunes")}
              >
                <ol className="insights-list rune-configurations">
                  {report?.runes.entries.map((r, index) => (
                    <li key={index}>
                      <ChampionRunes
                        configuration={r.configuration}
                        catalog={runeCatalog}
                        metrics={<RuneMetrics results={r.results} />}
                      />
                    </li>
                  ))}
                </ol>
              </SectionContent>
            </Card>
          </div>
          <div className="insights-skill-row">
            <div id="summoner-spells" className="insights-anchor-target">
              <ChampionSummonerSpells
                spells={report?.summonerSpells}
                patch={report?.context.patch}
              />
            </div>
            <div id="skill-order" className="insights-anchor-target">
              <ChampionSkillOrder
                section={report?.skillOrder}
                abilities={abilities}
                loading={loading}
                error={error}
              />
            </div>
          </div>
          <div id="equipment" className="insights-anchor-target">
            <ChampionEquipment
              report={report}
              loading={loading}
              error={error}
            />
          </div>
          <div id="relations" className="insights-anchor-target">
            {report && !rolelessMode ? (
              <ChampionRelations
                key={requestKey}
                context={report.context}
                backQuery={backQuery}
              />
            ) : rolelessMode ? (
              <Card className="insights-panel">
                <SectionHeader title={t("matchups")} />
                <p className="insights-filter-state" role="status">
                  {t("noLineRelations")}
                </p>
              </Card>
            ) : null}
          </div>
          <p className="insights-disclaimer">{t("association")}</p>
        </Container>
      </main>
    </LoadoutTooltips>
  );
}
