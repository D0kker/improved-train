"use client";
import { useLocale, useTranslations } from "next-intl";
import {
  Card,
  EmptyState,
  LoadingState,
  SectionHeader,
  StatusMessage,
} from "./design-system";
import { LoadoutTooltipButton } from "./champion-loadout-view";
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
  purchaseBuild?: PurchaseBuild;
  situationalItemsBySlot?: SituationalSlot[];
  elixirs?: EquipmentSection<TimedEquipmentEntry>;
};

type TimedItem = EquipmentItem & {
  acquisitionTiming: {
    medianSeconds: number;
    p25Seconds: number;
    p75Seconds: number;
  };
};
type TimedEquipmentEntry = EquipmentEntry &
  Pick<TimedItem, "acquisitionTiming">;
type SituationalSlot = Pick<
  EquipmentSection<TimedEquipmentEntry>,
  "status" | "coverage" | "entries"
> & {
  position: number;
};
type Acquisition = TimedItem & { purchaseComponents: TimedItem[] };
type PurchaseBuild = {
  coverage: EquipmentSection<never>["coverage"];
  coreBuild: {
    items: Acquisition[];
    games: number;
    pickRate: number;
    winRate: number;
  } | null;
  purchaseOrder: Acquisition[];
};

function acquisitionTime(seconds: number) {
  const rounded = Math.round(seconds);
  return [Math.floor(rounded / 60), rounded % 60]
    .map((value) => String(value).padStart(2, "0"))
    .join(":");
}

function AcquisitionIcon({
  item,
  showPrice = false,
}: {
  item: TimedItem;
  showPrice?: boolean;
}) {
  const t = useTranslations("insights");
  const locale = useLocale();
  const version = /^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(item.dataVersion)
    ? item.dataVersion
    : undefined;
  const catalog = useItemCatalog(locale, !!version, version);
  const asset = catalog?.[item.itemId];
  const name = asset?.name ?? item.name;
  const { medianSeconds, p25Seconds, p75Seconds } = item.acquisitionTiming;
  const time = acquisitionTime(medianSeconds);
  const price = asset?.totalGold?.toLocaleString(locale);
  return (
    <div className="acquisition-item">
      <LoadoutTooltipButton
        name={name}
        className="insights-item-icon acquisition-icon"
        description={[
          asset?.description,
          t("purchaseTiming", {
            time,
            low: acquisitionTime(p25Seconds),
            high: acquisitionTime(p75Seconds),
          }),
          price && t("purchasePrice", { price }),
          asset?.combineGold !== undefined &&
            t("purchaseCombine", {
              price: asset.combineGold.toLocaleString(locale),
            }),
        ]
          .filter(Boolean)
          .join("\n")}
      >
        {asset ? (
          <span
            aria-hidden="true"
            className="insights-item-icon"
            style={{
              backgroundImage: `url(/api/assets/item-sprites/${encodeURIComponent(asset.sprite)}?version=${encodeURIComponent(version ?? "")})`,
              backgroundPosition: `-${asset.x}px -${asset.y}px`,
            }}
          />
        ) : (
          <span aria-hidden="true">{item.itemId}</span>
        )}
      </LoadoutTooltipButton>
      <span>{name}</span>
      <small>
        <span aria-hidden="true">◷ </span>
        {time}
      </small>
      {showPrice && price && (
        <small
          className="acquisition-price"
          aria-label={t("purchasePrice", { price })}
        >
          <span aria-hidden="true">◈ </span>
          {price}
        </small>
      )}
    </div>
  );
}

function AcquisitionList({
  items,
  showPrice = false,
}: {
  items: Acquisition[];
  showPrice?: boolean;
}) {
  return (
    <ol className="acquisition-list">
      {items.map((item, index) => (
        <li key={index}>
          {index > 0 && (
            <span aria-hidden="true" className="acquisition-arrow">
              →
            </span>
          )}
          <AcquisitionIcon item={item} showPrice={showPrice} />
        </li>
      ))}
    </ol>
  );
}

function PurchaseBuildPanels({ build }: { build?: PurchaseBuild }) {
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const locale = useLocale();
  if (!build?.coreBuild) return null;
  const core = build.coreBuild;
  const percent = (value: number) =>
    (value / 100).toLocaleString(locale, {
      style: "percent",
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
  return (
    <>
      <section className="equipment-final-group">
        <div className="acquisition-heading">
          <h3>{t("coreBuild")}</h3>
          <LoadoutTooltipButton
            name={t("purchaseSampleTitle")}
            className="acquisition-info"
            description={t("purchaseSample", {
              games: core.games,
              eligible: build.coverage.eligibleObservations,
            })}
          >
            <span aria-hidden="true">ⓘ</span>
          </LoadoutTooltipButton>
        </div>
        <div className="acquisition-core">
          <AcquisitionList items={core.items} />
          <div className="acquisition-rates">
            <span>
              <strong>{percent(core.pickRate)}</strong>
              <small>{t("pickRate")}</small>
            </span>
            <span className="insights-winrate">
              <strong>{percent(core.winRate)}</strong>
              <small>{tier("winRate")}</small>
            </span>
          </div>
        </div>
      </section>
      {build.purchaseOrder.length > 0 && (
        <section className="equipment-final-group">
          <h3>{t("purchaseOrder")}</h3>
          <div
            className="acquisition-scroll"
            tabIndex={0}
            role="region"
            aria-label={t("purchaseOrder")}
          >
            <AcquisitionList items={build.purchaseOrder} showPrice />
          </div>
          {build.purchaseOrder.some(
            (item) => item.purchaseComponents.length > 0,
          ) && (
            <details className="acquisition-components">
              <summary>{t("purchaseComponents")}</summary>
              <ul>
                {build.purchaseOrder.map(
                  (item, index) =>
                    item.purchaseComponents.length > 0 && (
                      <li key={index}>
                        <strong>{index + 1}</strong>
                        <ul>
                          {item.purchaseComponents.map(
                            (part, componentIndex) => (
                              <li key={componentIndex}>
                                <AcquisitionIcon item={part} showPrice />
                              </li>
                            ),
                          )}
                        </ul>
                      </li>
                    ),
                )}
              </ul>
            </details>
          )}
        </section>
      )}
    </>
  );
}

function ItemIdentity({
  item,
  quantity,
  timing,
}: {
  item: EquipmentItem;
  quantity?: number;
  timing?: TimedEquipmentEntry;
}) {
  const locale = useLocale();
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const version = /^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(item.dataVersion)
    ? item.dataVersion
    : undefined;
  const catalog = useItemCatalog(locale, !!version, version);
  const asset = catalog?.[item.itemId];
  const name =
    asset?.name ?? (timing ? item.name : t("itemId", { id: item.itemId }));
  const percent = (value: number) =>
    (value / 100).toLocaleString(locale, {
      style: "percent",
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    });
  const icon = asset ? (
    <span
      role={timing ? undefined : "img"}
      aria-hidden={timing ? true : undefined}
      aria-label={timing ? undefined : name}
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
  );
  return (
    <div className="equipment-identity">
      {timing ? (
        <LoadoutTooltipButton
          name={name}
          className="insights-item-icon equipment-timed-icon"
          description={[
            asset?.description,
            asset?.totalGold !== undefined &&
              t("purchasePrice", {
                price: asset.totalGold.toLocaleString(locale),
              }),
            t("purchaseTiming", {
              time: acquisitionTime(timing.acquisitionTiming.medianSeconds),
              low: acquisitionTime(timing.acquisitionTiming.p25Seconds),
              high: acquisitionTime(timing.acquisitionTiming.p75Seconds),
            }),
            t("itemObservations", { count: timing.results.games }),
            `${tier("winRate")} ${percent(timing.results.winRate)}`,
          ]
            .filter(Boolean)
            .join("\n")}
        >
          {icon}
        </LoadoutTooltipButton>
      ) : (
        icon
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
}: {
  entry: { frequencyPercent: number; results: EquipmentResults };
  frequency: string;
  eligible: number;
}) {
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const locale = useLocale();
  const pct = (n: number) =>
    `${n.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  const hasResults = entry.results.games > 0;
  return (
    <div className="equipment-metrics equipment-metrics-compact">
      <strong className="equipment-frequency">
        {eligible > 0 ? pct(entry.frequencyPercent) : "—"}
        <small>{frequency}</small>
      </strong>
      <strong className="tier-winrate">
        {hasResults ? pct(entry.results.winRate) : "—"}
        <small>{tier("winRate")}</small>
      </strong>
      {!hasResults && <small>{t("equipmentNoData")}</small>}
    </div>
  );
}

function EquipmentPanel<T>({
  title,
  section,
  children,
  loading,
  error,
  className,
  hasAdditionalContent = false,
}: {
  title: string;
  section?: EquipmentSection<T>;
  children: React.ReactNode;
  loading: boolean;
  error?: number;
  className?: string;
  hasAdditionalContent?: boolean;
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
      <SectionHeader title={title} />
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
          {section?.entries.length || hasAdditionalContent ? (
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
    section: EquipmentSection<EquipmentEntry | TimedEquipmentEntry> | undefined,
    frequency: string,
    className = "",
    entries = section?.entries ?? [],
    timed = false,
  ) => (
    <ol className={`insights-list equipment-list ${className}`}>
      {entries.map((entry) => (
        <li key={entry.itemId}>
          <ItemIdentity
            item={entry}
            timing={timed && "acquisitionTiming" in entry ? entry : undefined}
          />
          <EquipmentMetrics
            entry={entry}
            frequency={frequency}
            eligible={section?.coverage.eligibleObservations ?? 0}
          />
        </li>
      ))}
    </ol>
  );
  const slots = report?.situationalItemsBySlot ?? [];
  const hasSlots = slots.some((slot) => slot.entries.length > 0);
  const elixirs = report?.elixirs;
  return (
    <section className="champion-equipment" aria-labelledby="equipment-title">
      <h2 id="equipment-title">{t("equipmentTitle")}</h2>
      {catalog && Object.keys(catalog).length === 0 && (
        <p role="status" className="insights-coverage">
          {t("catalogUnavailable")}
        </p>
      )}
      <EquipmentPanel
        title={t("startingBuilds")}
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
      <div className="equipment-accessories">
        <EquipmentPanel
          title={t("boots")}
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
        <EquipmentPanel
          title={t("trinkets")}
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
      </div>
      <EquipmentPanel
        title={t("finalItems")}
        section={report?.finalItems}
        loading={loading}
        error={error}
        className="equipment-finals"
        hasAdditionalContent={hasSlots || !!report?.purchaseBuild?.coreBuild}
      >
        <PurchaseBuildPanels build={report?.purchaseBuild} />
        {(
          [
            {
              label: "frequentItems",
              entries: report?.purchaseBuild?.coreBuild
                ? undefined
                : report?.finalItems.entries.slice(0, 3),
            },
            {
              label: "situationalItems",
              entries: hasSlots
                ? undefined
                : report?.finalItems.entries.slice(3, 8),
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
                `equipment-final-list equipment-${label === "frequentItems" ? "core" : "situational"}-list`,
                entries,
              )}
            </section>
          ) : null,
        )}
        {hasSlots && (
          <section
            className="equipment-final-group"
            aria-labelledby="situational-slots"
          >
            <h3 id="situational-slots">{t("situationalItems")}</h3>
            <div className="equipment-slot-grid">
              {slots.map((slot) => (
                <section
                  key={slot.position}
                  className="equipment-slot"
                  aria-labelledby={`equipment-slot-${slot.position}`}
                >
                  <h4 id={`equipment-slot-${slot.position}`}>
                    {t("itemSlot", { position: slot.position })}
                  </h4>
                  {slot.entries.length > 0 ? (
                    itemList(
                      {
                        ...slot,
                        observationType: "completed_purchase_position",
                      },
                      t("equipmentPurchase"),
                      "equipment-slot-list",
                      slot.entries,
                      true,
                    )
                  ) : (
                    <p className="equipment-slot-empty">
                      {t("slotUnavailable")}
                    </p>
                  )}
                </section>
              ))}
            </div>
          </section>
        )}
      </EquipmentPanel>
      {!!elixirs?.entries.length && (
        <EquipmentPanel
          title={t("elixirs")}
          section={elixirs}
          loading={loading}
          error={error}
          className="equipment-elixirs"
        >
          {itemList(
            elixirs,
            t("equipmentUsage"),
            "equipment-trinket-list",
            elixirs.entries,
            true,
          )}
        </EquipmentPanel>
      )}
    </section>
  );
}
