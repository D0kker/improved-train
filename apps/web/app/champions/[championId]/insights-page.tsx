"use client";
import Link from "next/link";
import { useEffect, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { SiteHeader } from "@/src/site-header";
import { ChampionIcon } from "@/src/champion-icon";
import { useItemCatalog } from "@/src/match-inventory";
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
export type InsightsReport = {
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
    configuration: {
      primaryStyle: number | null;
      secondaryStyle: number | null;
      keystone: number | null;
      selections: number[];
      statShards: (number | null)[];
    };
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
  const catalog = useItemCatalog(locale, !!report?.items.entries.length);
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
  function percent(value: number) {
    return `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  }
  function roleLabel(role: string) {
    return tier(
      `roles.${(["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY", "UNKNOWN"] as const).find((x) => x === role) ?? "UNKNOWN"}`,
    );
  }

  return (
    <>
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
                    description={t("observations", {
                      count: report.summary.games,
                    })}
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
          <div className="insights-grid">
            <Card className="insights-panel">
              <SectionHeader title={t("runes")} />
              <SectionContent
                loading={loading}
                error={error}
                section={report?.runes}
                empty={t("noRunes")}
              >
                <ol className="insights-list">
                  {report?.runes.entries.map((r, index) => (
                    <li key={index}>
                      <div className="insights-rune">
                        <strong>
                          {t("keystone", {
                            id: r.configuration.keystone ?? "—",
                          })}
                        </strong>
                        <p>
                          {t("styles", {
                            primary: r.configuration.primaryStyle ?? "—",
                            secondary: r.configuration.secondaryStyle ?? "—",
                          })}
                        </p>
                        <p>
                          {t("selections", {
                            ids: r.configuration.selections.join(" · "),
                          })}
                        </p>
                        {!!r.configuration.statShards.length && (
                          <p>
                            {t("shards", {
                              ids: r.configuration.statShards
                                .map((x) => x ?? "—")
                                .join(" · "),
                            })}
                          </p>
                        )}
                      </div>
                      <Metrics results={r.results} />
                    </li>
                  ))}
                </ol>
              </SectionContent>
            </Card>
            <Card className="insights-panel">
              <SectionHeader title={t("items")} />
              <SectionContent
                loading={loading}
                error={error}
                section={report?.items}
                empty={t("noItems")}
              >
                {catalog && Object.keys(catalog).length === 0 && (
                  <p role="status">{t("catalogUnavailable")}</p>
                )}
                <ol className="insights-list">
                  {report?.items.entries.map((item) => {
                    const asset = catalog?.[String(item.itemId)];
                    const name =
                      asset?.name ?? t("itemId", { id: item.itemId });
                    const knownKind = asset?.isBoots
                      ? "boots"
                      : ((
                          [
                            "boots",
                            "trinket",
                            "completed",
                            "component",
                            "consumable",
                            "standalone",
                          ] as const
                        ).find((x) => x === item.kind) ?? "unknown");
                    return (
                      <li key={item.itemId}>
                        <div className="insights-item">
                          {asset ? (
                            <span
                              role="img"
                              aria-label={name}
                              className="insights-item-icon"
                              style={{
                                backgroundImage: `url(/api/assets/item-sprites/${encodeURIComponent(asset.sprite)})`,
                                backgroundPosition: `-${asset.x}px -${asset.y}px`,
                              }}
                            />
                          ) : (
                            <span
                              className="insights-item-icon insights-item-fallback"
                              aria-hidden="true"
                            >
                              ?
                            </span>
                          )}
                          <strong>
                            {name}
                            <small>{t(`kinds.${knownKind}`)}</small>
                          </strong>
                        </div>
                        <Metrics results={item.results} />
                      </li>
                    );
                  })}
                </ol>
              </SectionContent>
            </Card>
          </div>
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
    </>
  );
}
