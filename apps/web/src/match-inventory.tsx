"use client";
import { useId, useState } from "react";
import { useTranslations } from "next-intl";

type Item = { name: string; sprite: string; x: number; y: number };
export type ItemCatalog = Record<string, Item>;

function Slot({ item, label }: { item?: Item; label: string }) {
  const id = useId();
  const [open, setOpen] = useState(false);
  return (
    <li
      className="inventory-slot"
      onPointerEnter={(e) => {
        if (e.pointerType === "mouse") setOpen(true);
      }}
      onPointerLeave={(e) => {
        if (
          e.pointerType === "mouse" &&
          !e.currentTarget.contains(document.activeElement)
        )
          setOpen(false);
      }}
    >
      <button
        type="button"
        aria-label={label}
        aria-describedby={open ? id : undefined}
        onFocus={() => setOpen(true)}
        onBlur={() => setOpen(false)}
        onClick={() => setOpen(true)}
        onKeyDown={(e) => {
          if (e.key === "Escape") setOpen(false);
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
  catalog,
}: {
  ids?: number[] | null;
  catalog: ItemCatalog | null;
}) {
  const t = useTranslations("dashboard");
  if (
    !Array.isArray(ids) ||
    ids.length !== 7 ||
    !ids.every((id) => Number.isInteger(id) && id >= 0 && id <= 99999)
  )
    return (
      <span className="inventory-unavailable">{t("inventoryUnavailable")}</span>
    );
  return (
    <ul className="match-inventory" aria-label={t("inventory")}>
      {ids.map((id, index) => {
        const item = id > 0 ? catalog?.[id] : undefined;
        const label =
          id === 0
            ? t("emptyItemSlot")
            : item?.name || (catalog ? t("unknownItem") : t("loadingItem"));
        return <Slot key={index} item={item} label={label} />;
      })}
    </ul>
  );
}
