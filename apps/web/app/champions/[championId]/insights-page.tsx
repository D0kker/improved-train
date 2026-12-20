"use client";
import Link from "next/link";
import { useEffect, useState } from "react";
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
function Metrics({ results }: { results: Results }) {
  const tier = useTranslations("tierList");
  const t = useTranslations("insights");
  const locale = useLocale();
  const percent = (value: number) =>
    `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  return (
    <div className="insights-result">
      <span>
        {t("games", { count: results.games })}
        <small>
          {t("record", { wins: results.wins, losses: results.losses })}
        </small>
      </span>
      <strong className="tier-winrate">
        {percent(results.winRate)}
        <small>{tier("winRate")}</small>
      </strong>
      <strong className="tier-wilson">
        {percent(results.wilsonLower95)}
        <small>{t("score")}</small>
      </strong>
    </div>
  );
}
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
  const [retry, setRetry] = useState(0);
  const params = new URLSearchParams();
  for (const key of ["role", "patch", "queueId", "region"])
    if (filters[key]) params.set(key, filters[key]);
  const query = params.toString();
  const requestKey = `${championId}?${query}:${retry}`;
  const [state, setState] = useState<{
    key: string;
    report?: InsightsReport;
    error?: number;
  }>({ key: "" });
  const current = state.key === requestKey ? state : undefined;
  const report = current?.report;
  const error = current?.error;
  const loading = !report && !error;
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
      `roles.${(["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY", "UNKNOWN"] as const).find((x) => x === role) ?? "UNKNOWN"}`,
    );
  }

  return (
    <LoadoutTooltips key={`${requestKey}:${locale}`}>
      <SiteHeader />
      <main id="main-content" className="tier-page insights-page" tabIndex={-1}>
        <Container size="wide">
          <Link href={backHref} className="insights-back">
            ← {t("back")}
          </Link>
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
              <Card className="insights-header">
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
                        {roleLabel(report.context.role)} ·{" "}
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
            <Card className="insights-panel">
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
            <ChampionSummonerSpells
              spells={report?.summonerSpells}
              patch={report?.context.patch}
            />
            <ChampionSkillOrder
              section={report?.skillOrder}
              abilities={abilities}
              loading={loading}
              error={error}
            />
          </div>
          <ChampionEquipment report={report} loading={loading} error={error} />
          <Card className="insights-panel">
            <SectionHeader
              title={t("matchups")}
              description={t("matchupNote")}
            />
            <SectionContent
              loading={loading}
              error={error}
              section={report?.matchups}
              empty={
                report?.matchups.coverage.observations
                  ? t("noDifficult")
                  : t("noOpponents")
              }
            >
              <ol className="insights-list insights-matchups">
                {report?.matchups.entries.map((m) => (
                  <li key={`${m.championId}:${m.role}`}>
                    <div className="insights-item">
                      <ChampionIcon
                        championId={m.championId}
                        championName={m.championName}
                      />
                      <strong>
                        {m.championName}
                        <small>{roleLabel(m.role)}</small>
                      </strong>
                    </div>
                    <Metrics results={m.results} />
                    <p className="insights-coverage">
                      {t("losses", { rate: percent(m.lossRate) })} ·{" "}
                      {t("upper", { rate: percent(m.results.wilsonUpper95) })}
                    </p>
                  </li>
                ))}
              </ol>
            </SectionContent>
          </Card>
          <p className="insights-disclaimer">{t("association")}</p>
        </Container>
      </main>
    </LoadoutTooltips>
  );
}
