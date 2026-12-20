"use client";
import { useEffect, useId, useState } from "react";
import { useTranslations } from "next-intl";

type Item = {
  name: string;
  sprite: string;
  x: number;
  y: number;
  isBoots?: true;
  description?: string;
  totalGold?: number;
  combineGold?: number;
};
export type ItemCatalog = Record<string, Item>;

const itemCatalogRequests = new Map<string, Promise<ItemCatalog>>();

function requestItemCatalog(
  locale: string,
  version?: string,
): Promise<ItemCatalog> {
  const key = `schema=2:${locale}:${version ?? "default"}`;
  const pending = itemCatalogRequests.get(key);
  if (pending) return pending;
  const request = fetch(
    `/api/assets/item-catalog?locale=${encodeURIComponent(locale)}&schema=2${version ? `&version=${encodeURIComponent(version)}` : ""}`,
  )
    .then((response) => {
      if (!response.ok) throw new Error("catalog unavailable");
      return response.json() as Promise<ItemCatalog>;
    })
    .catch((error: unknown) => {
      itemCatalogRequests.delete(key);
      throw error;
    });
  itemCatalogRequests.set(key, request);
  return request;
}

export function useItemCatalog(
  locale: string,
  enabled: boolean,
  version?: string,
) {
  const requestKey = `${locale}:${version ?? "default"}`;
  const [loaded, setLoaded] = useState<{
    locale: string;
    items: ItemCatalog;
  } | null>(null);
  useEffect(() => {
    if (!enabled) return;
    let active = true;
    void requestItemCatalog(locale, version)
      .then((items) => {
        if (active) setLoaded({ locale: requestKey, items });
      })
      .catch(() => {
        if (active) setLoaded({ locale: requestKey, items: {} });
      });
    return () => {
      active = false;
    };
  }, [enabled, locale, version, requestKey]);
  return loaded?.locale === requestKey ? loaded.items : null;
}

function Slot({
  item,
  label,
  className,
}: {
  item?: Item;
  label: string;
  className?: string;
}) {
  const id = useId();
  const [open, setOpen] = useState(false);
  useEffect(() => {
    if (!open) return;
    const closeOnScroll = () => setOpen(false);
    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    window.addEventListener("scroll", closeOnScroll, true);
    window.addEventListener("keydown", closeOnEscape);
    return () => {
      window.removeEventListener("scroll", closeOnScroll, true);
      window.removeEventListener("keydown", closeOnEscape);
    };
  }, [open]);
  return (
    <li
      className={className ? `inventory-slot ${className}` : "inventory-slot"}
      onMouseLeave={() => setOpen(false)}
      onPointerLeave={() => setOpen(false)}
    >
      <button
        type="button"
        aria-label={label}
        aria-describedby={open ? id : undefined}
        onMouseEnter={() => setOpen(true)}
        onPointerEnter={() => setOpen(true)}
        onFocus={() => setOpen(true)}
        onBlur={() => setOpen(false)}
        onClick={({ nativeEvent }) => {
          // Touch may focus the button before dispatching the same gesture's click.
          if (
            "pointerType" in nativeEvent &&
            nativeEvent.pointerType === "touch"
          )
            setOpen(true);
          else setOpen((current) => !current);
        }}
      >
        {item &&
        /^item\d{1,2}\.png$/.test(item.sprite) &&
        Number.isInteger(item.x) &&
        Number.isInteger(item.y) &&
        item.x >= 0 &&
        item.y >= 0 &&
        item.x <= 432 &&
        item.y <= 432 ? (
          <span
            className="inventory-icon"
            aria-hidden="true"
            style={{
              backgroundImage: `url(/api/assets/item-sprites/${item.sprite})`,
              backgroundPosition: `${(-item.x * 2) / 3}px ${(-item.y * 2) / 3}px`,
            }}
          />
        ) : (
          <span className="inventory-placeholder" aria-hidden="true" />
        )}
      </button>
      {open ? (
        <span role="tooltip" id={id} className="inventory-tooltip">
          {label}
        </span>
      ) : null}
    </li>
  );
}
export function MatchInventory({
  ids,
  roleBoundItemId,
  teamPosition,
  catalog,
}: {
  ids?: number[] | null;
  roleBoundItemId?: number | null;
  teamPosition?: string | null;
  catalog: ItemCatalog | null;
}) {
  const t = useTranslations("dashboard");
  const roleBoundId =
    teamPosition === "BOTTOM" &&
    typeof roleBoundItemId === "number" &&
    Number.isInteger(roleBoundItemId) &&
    roleBoundItemId > 0 &&
    roleBoundItemId <= 99999
      ? roleBoundItemId
      : null;
  if (
    !Array.isArray(ids) ||
    ids.length !== 7 ||
    !ids.every((id) => Number.isInteger(id) && id >= 0 && id <= 99999)
  )
    return (
      <span className="inventory-unavailable">{t("inventoryUnavailable")}</span>
    );
  const roleBoundItem =
    roleBoundId === null ? undefined : catalog?.[roleBoundId];
  const unresolvedItem = catalog ? t("unknownItem") : t("loadingItem");
  return (
    <ul className="match-inventory" aria-label={t("inventory")}>
      {roleBoundItem?.isBoots === true ? (
        <Slot
          key="role-bound"
          item={roleBoundItem}
          label={roleBoundItem.name}
          className="inventory-role-bound"
        />
      ) : null}
      {ids.map((id, index) => {
        const item = id > 0 ? catalog?.[id] : undefined;
        const label =
          id === 0 ? t("emptyItemSlot") : item?.name || unresolvedItem;
        return (
          <Slot
            key={index}
            item={item}
            label={label}
            className={
              index === ids.length - 1 ? "inventory-trinket" : undefined
            }
          />
        );
      })}
    </ul>
  );
}
