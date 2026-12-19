"use client";

import { useId } from "react";
import { useLocale, useTranslations } from "next-intl";
import type { Ability } from "./champion-loadout";
import {
  ChampionAbilityIcon,
  LoadoutTooltipButton,
} from "./champion-loadout-view";
import {
  Card,
  EmptyState,
  LoadingState,
  SectionHeader,
  StatusMessage,
} from "./design-system";

export type SkillOrderSection = {
  status: "available" | "partial" | "insufficient_data" | "error";
  reason?: string;
  priority: string[];
  sequence: {
    position: number;
    championLevel: number | null;
    ability: string;
    rank: number;
  }[];
  winRate: number | null;
  pickRate: number | null;
  eligibleObservations: number;
  observations: number;
  wins: number;
  coverage: {
    totalObservations: number;
    timelineObservations: number;
    validObservations: number;
    completeObservations: number;
    excludedObservations: number;
  };
  isComplete: boolean;
  axis: "learningPosition";
  selection: "completeSequence" | "observedPrefix";
  prefixLength: number;
};

const keys = ["Q", "W", "E", "R"] as const;
const positions = Array.from({ length: 18 }, (_, index) => index + 1);

export function ChampionSkillOrder({
  section,
  abilities,
  loading,
  error,
}: {
  section?: SkillOrderSection;
  abilities?: (Ability | null)[];
  loading: boolean;
  error?: number;
}) {
  const t = useTranslations("insights");
  const common = useTranslations("common");
  const tier = useTranslations("tierList");
  const locale = useLocale();
  const id = useId();
  const titleId = `${id}-title`;
  const captionId = `${id}-caption`;
  const available =
    section &&
    (section.status === "available" || section.status === "partial") &&
    section.sequence.length > 0;
  const percent = (value: number | null) =>
    value === null || !Number.isFinite(value)
      ? "—"
      : `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  const missingDescription = !section
    ? t("skillOrderApiMissing")
    : section.reason === "no_observations"
      ? t("skillOrderNoObservations")
      : section.reason === "missing_timeline"
        ? t("skillOrderMissingTimeline")
        : section.reason === "unreconstructible_events"
          ? t("skillOrderUnreconstructible")
          : section.reason === "insufficient_repeated_sequences"
            ? t("skillOrderNotRepeated")
            : t("skillOrderMissing");
  const partial = available && !section.isComplete;
  const priority =
    section?.priority.filter(
      (key) => key === "Q" || key === "W" || key === "E",
    ) ?? [];
  return (
    <Card className="insights-panel skill-order-panel">
      <section aria-labelledby={titleId}>
        <div className="skill-order-heading">
          <SectionHeader title={t("skillOrder")} titleId={titleId} />
          {partial && (
            <span className="skill-order-partial">
              {t("skillOrderPartial")}
            </span>
          )}
        </div>
        {loading ? (
          <LoadingState message={common("loading")} />
        ) : error || section?.status === "error" ? (
          <StatusMessage variant="error" title={t("error")}>
            <p>{t("unavailable")}</p>
          </StatusMessage>
        ) : !available ? (
          <EmptyState
            title={t(
              section ? "skillOrderInsufficient" : "skillOrderUnavailable",
            )}
            description={missingDescription}
          />
        ) : (
          <div className="skill-order-layout">
            <div
              className="skill-order-scroll"
              role="region"
              aria-label={t("skillOrderMatrix")}
              aria-describedby={captionId}
              tabIndex={0}
            >
              <table className="skill-order-matrix">
                <caption id={captionId}>
                  <span aria-hidden="true">{t("skillOrderAxisLabel")}</span>
                  <span className="sr-only">{t("skillOrderAxis")}</span>
                </caption>
                <colgroup>
                  <col className="skill-order-icon-column" />
                  {positions.map((position) => (
                    <col key={position} />
                  ))}
                </colgroup>
                <thead>
                  <tr>
                    <th scope="col">
                      <span aria-hidden="true">#</span>
                      <span className="sr-only">{t("skillOrderAbility")}</span>
                    </th>
                    {positions.map((position) => (
                      <th
                        key={position}
                        scope="col"
                        aria-label={t("skillOrderPosition", { position })}
                      >
                        {position}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {keys.map((key, index) => {
                    const ability = abilities?.[index + 1];
                    const name = ability?.name ?? key;
                    return (
                      <tr
                        key={key}
                        className={`skill-order-${key.toLowerCase()}`}
                      >
                        <th scope="row">
                          <ChampionAbilityIcon
                            ability={ability}
                            abilityKey={key}
                            className="skill-order-ability"
                          />
                        </th>
                        {positions.map((position) => {
                          const step = section.sequence.find(
                            (entry) =>
                              entry.position === position &&
                              entry.ability === key,
                          );
                          return (
                            <td key={position}>
                              {step ? (
                                <LoadoutTooltipButton
                                  name={t("skillOrderCell", {
                                    position,
                                    ability: name,
                                    rank: step.rank,
                                  })}
                                  description=""
                                  className="skill-order-cell skill-order-cell-active"
                                >
                                  {key}
                                </LoadoutTooltipButton>
                              ) : (
                                <span
                                  className="skill-order-cell"
                                  aria-hidden="true"
                                />
                              )}
                            </td>
                          );
                        })}
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            <dl className="skill-order-summary">
              <div>
                <dt>{t("skillOrderPriority")}</dt>
                <dd className="skill-order-priority">
                  {priority.length ? (
                    priority.map((key, index) => (
                      <span key={`${index}-${key}`}>
                        <span
                          className={`skill-order-priority-key skill-order-${key.toLowerCase()}`}
                        >
                          {key}
                        </span>
                        {index < priority.length - 1 && (
                          <span
                            className="skill-order-priority-separator"
                            aria-label={t("skillOrderThen")}
                          >
                            {" "}
                            &gt;{" "}
                          </span>
                        )}
                      </span>
                    ))
                  ) : (
                    <span aria-label={t("skillOrderPriorityMissing")}>—</span>
                  )}
                </dd>
              </div>
              <div>
                <dt>{tier("winRate")}</dt>
                <dd className="skill-order-winrate">
                  {percent(section.winRate)}
                </dd>
              </div>
              <div>
                <dt>{t("skillOrderPickRate")}</dt>
                <dd>{percent(section.pickRate)}</dd>
              </div>
            </dl>
          </div>
        )}
      </section>
    </Card>
  );
}
