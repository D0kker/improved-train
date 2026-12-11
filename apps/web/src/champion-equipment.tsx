"use client";
import { useLocale, useTranslations } from "next-intl";
import {
  Card,
  EmptyState,
  LoadingState,
  SectionHeader,
  StatusMessage,
} from "./design-system";
import { useItemCatalog } from "./match-inventory";

export type EquipmentResults = {
  games: number;
  wins: number;
  losses: number;
  winRate: number;
  wilsonLower95: number;
  wilsonUpper95: number;
};
export type EquipmentItem = {
  itemId: number;
  name: string;
  dataVersion: string;
};
export type EquipmentEntry = EquipmentItem & {
  stage: string;
  frequencyPercent: number;
  results: EquipmentResults;
};
export type StartingEntry = {
  key: string;
  items: (EquipmentItem & { quantity: number })[];
  frequencyPercent: number;
  results: EquipmentResults;
};
export type EquipmentSection<T> = {
  status: string;
  observationType: string;
  coverage: {
    totalObservations: number;
    eligibleObservations: number;
    uncoveredObservations: number;
    groups: number;
    shownEntries: number;
  };
  entries: T[];
};
export type ChampionEquipmentReport = {
  startingWindowSeconds: number;
  startingBuilds: EquipmentSection<StartingEntry>;
  boots: EquipmentSection<EquipmentEntry>;
  trinkets: EquipmentSection<EquipmentEntry>;
  finalItems: EquipmentSection<EquipmentEntry>;
};

function ItemIdentity({
  item,
  quantity,
}: {
  item: EquipmentItem;
  quantity?: number;
}) {
  const locale = useLocale();
  const t = useTranslations("insights");
  const version = /^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(item.dataVersion)
    ? item.dataVersion
    : undefined;
  const catalog = useItemCatalog(locale, !!version, version);
  const asset = catalog?.[String(item.itemId)];
  const name = asset?.name ?? t("itemId", { id: item.itemId });
  return (
    <div className="equipment-identity">
      {asset ? (
        <span
          role="img"
          aria-label={name}
          className="insights-item-icon"
          style={{
            backgroundImage: `url(/api/assets/item-sprites/${encodeURIComponent(asset.sprite)}${version ? `?version=${encodeURIComponent(version)}` : ""})`,
            backgroundPosition: `-${asset.x}px -${asset.y}px`,
          }}
        />
      ) : (
        <span
          aria-hidden="true"
          className="insights-item-icon insights-item-fallback"
        >
          {item.itemId}
        </span>
      )}
      <span className="equipment-item-name">
        {name}
        {quantity !== undefined && quantity > 1 && (
          <strong className="equipment-quantity"> ×{quantity}</strong>
        )}
      </span>
      {catalog && !asset && (
        <span className="sr-only">{t("catalogUnavailable")}</span>
      )}
    </div>
  );
}

function EquipmentMetrics({
  entry,
  frequency,
  eligible,
  detailed = false,
}: {
  entry: { frequencyPercent: number; results: EquipmentResults };
  frequency: string;
  eligible: number;
  detailed?: boolean;
}) {
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const locale = useLocale();
  const pct = (n: number) =>
    `${n.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  const hasResults = entry.results.games > 0;
  return (
    <div
      className={`equipment-metrics${detailed ? "" : " equipment-metrics-compact"}`}
    >
      <strong className="equipment-frequency">
        {eligible > 0 ? pct(entry.frequencyPercent) : "—"}
        <small>{frequency}</small>
      </strong>
      <strong className="tier-winrate">
        {hasResults ? pct(entry.results.winRate) : "—"}
        <small>{tier("winRate")}</small>
      </strong>
      {!hasResults && !detailed && <small>{t("equipmentNoData")}</small>}
      {detailed && (
        <>
          <span className="equipment-sample">
            {t("games", { count: entry.results.games })}
            <small>
              {hasResults
                ? t("record", {
                    wins: entry.results.wins,
                    losses: entry.results.losses,
                  })
                : t("equipmentNoData")}
            </small>
          </span>
          <strong className="tier-wilson">
            {hasResults ? pct(entry.results.wilsonLower95) : "—"}
            <small>{t("score")}</small>
          </strong>
        </>
      )}
    </div>
  );
}

function EquipmentPanel<T>({
  title,
  description,
  section,
  children,
  loading,
  error,
  className,
}: {
  title: string;
  description: string;
  section?: EquipmentSection<T>;
  children: React.ReactNode;
  loading: boolean;
  error?: number;
  className?: string;
}) {
  const t = useTranslations("insights");
  const common = useTranslations("common");
  const reason =
    section?.status === "catalog_unavailable"
      ? t("equipmentCatalogMissing")
      : section?.status === "insufficient_timeline"
        ? t(
            section.observationType === "initial_inventory_at_window_end"
              ? "equipmentTimelineMissing"
              : "equipmentEventsMissing",
          )
        : t("equipmentNoObservations");
  return (
    <Card className={`insights-panel equipment-panel ${className ?? ""}`}>
      <SectionHeader title={title} description={description} />
      {loading ? (
        <LoadingState message={common("loading")} />
      ) : error ? (
        <StatusMessage variant="error" title={t("error")}>
          <p>{t("unavailable")}</p>
        </StatusMessage>
      ) : (
        <>
          {(section?.status === "error" ||
            section?.status === "partial_error") && (
            <StatusMessage variant="error" title={t("error")}>
              <p>{t("equipmentPartialError")}</p>
            </StatusMessage>
          )}
          <p className="insights-coverage">
            {t("equipmentCoverage", {
              eligible: section?.coverage.eligibleObservations ?? 0,
              total: section?.coverage.totalObservations ?? 0,
              uncovered: section?.coverage.uncoveredObservations ?? 0,
            })}
          </p>
          {section?.entries.length ? (
            children
          ) : section?.status === "error" ||
            section?.status === "partial_error" ? null : (
            <EmptyState title={t("equipmentNoData")} description={reason} />
          )}
        </>
      )}
    </Card>
  );
}

export function ChampionEquipment({
  report,
  loading,
  error,
}: {
  report?: ChampionEquipmentReport;
  loading: boolean;
  error?: number;
}) {
  const t = useTranslations("insights");
  const locale = useLocale();
  const rawVersion =
    report?.startingBuilds.entries[0]?.items[0]?.dataVersion ??
    report?.finalItems.entries[0]?.dataVersion ??
    report?.boots.entries[0]?.dataVersion ??
    report?.trinkets.entries[0]?.dataVersion;
  const version =
    rawVersion && /^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(rawVersion)
      ? rawVersion
      : undefined;
  const catalog = useItemCatalog(locale, !!version, version);
  const itemList = (
    section: EquipmentSection<EquipmentEntry> | undefined,
    frequency: string,
    className = "",
    entries = section?.entries ?? [],
    detailed = false,
  ) => (
    <ol className={`insights-list equipment-list ${className}`}>
      {entries.map((entry) => (
        <li key={entry.itemId}>
          <ItemIdentity item={entry} />
          {(entry.stage === "upgraded" || entry.stage === "upgrade") && (
            <p className="equipment-stage">{t("equipmentBootUpgrade")}</p>
          )}
          <EquipmentMetrics
            entry={entry}
            frequency={frequency}
            eligible={section?.coverage.eligibleObservations ?? 0}
            detailed={detailed}
          />
        </li>
      ))}
    </ol>
  );
  return (
    <section className="champion-equipment" aria-labelledby="equipment-title">
      <h2 id="equipment-title">{t("equipmentTitle")}</h2>
      {catalog && Object.keys(catalog).length === 0 && (
        <p role="status" className="insights-coverage">
          {t("catalogUnavailable")}
        </p>
      )}
      <div className="equipment-opening">
        <EquipmentPanel
          title={t("startingBuilds")}
          description={t("startingDescription", {
            seconds: report?.startingWindowSeconds ?? 120,
          })}
          section={report?.startingBuilds}
          loading={loading}
          error={error}
        >
          <ol className="insights-list equipment-starting-list">
            {report?.startingBuilds.entries.map((entry) => (
              <li key={entry.key}>
                <div className="equipment-starting-items">
                  {entry.items.map((item) => (
                    <ItemIdentity
                      key={item.itemId}
                      item={item}
                      quantity={item.quantity}
                    />
                  ))}
                </div>
                <EquipmentMetrics
                  entry={entry}
                  frequency={t("equipmentUsage")}
                  eligible={
                    report?.startingBuilds.coverage.eligibleObservations ?? 0
                  }
                />
              </li>
            ))}
          </ol>
        </EquipmentPanel>
        <EquipmentPanel
          title={t("boots")}
          description={t("bootsDescription")}
          section={report?.boots}
          loading={loading}
          error={error}
        >
          {itemList(
            report?.boots,
            t("equipmentPurchase"),
            "equipment-boots-list",
          )}
        </EquipmentPanel>
      </div>
      <EquipmentPanel
        title={t("trinkets")}
        description={t("trinketsDescription")}
        section={report?.trinkets}
        loading={loading}
        error={error}
        className="equipment-trinkets"
      >
        {itemList(
          report?.trinkets,
          t("equipmentUsage"),
          "equipment-trinket-list",
        )}
      </EquipmentPanel>
      <EquipmentPanel
        title={t("finalItems")}
        description={t("finalItemsDescription")}
        section={report?.finalItems}
        loading={loading}
        error={error}
        className="equipment-finals"
      >
        {(
          [
            {
              label: "coreBuild",
              entries: report?.finalItems.entries.slice(0, 3),
            },
            {
              label: "situationalItems",
              entries: report?.finalItems.entries.slice(3, 8),
            },
          ] as const
        ).map(({ label, entries }) =>
          entries?.length ? (
            <section
              key={label}
              className="equipment-final-group"
              aria-labelledby={label}
            >
              <h3 id={label}>{t(label)}</h3>
              {itemList(
                report?.finalItems,
                t("equipmentAppearance"),
                "equipment-final-list",
                entries,
                true,
              )}
            </section>
          ) : null,
        )}
      </EquipmentPanel>
    </section>
  );
}
