"use client";

import {
  createContext,
  useContext,
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { createPortal } from "react-dom";
import { useLocale, useTranslations } from "next-intl";
import { EchoTooltip } from "./design-system";
import {
  abilityKeys,
  type Ability,
  resolveRuneConfiguration,
  type LoadoutIcon,
  type RuneCatalog,
  type RuneConfiguration,
} from "./champion-loadout";

export function useLoadoutResource<T>(
  patch: string | undefined | null,
  locale: string,
  championId?: number,
) {
  const url =
    patch && /^\d{1,3}\.\d{1,3}$/.test(patch)
      ? "/api/assets/champion-loadout?" +
        new URLSearchParams({
          patch,
          locale,
          ...(championId ? { championId: String(championId) } : {}),
        })
      : null;
  const [resource, setResource] = useState<{ url: string; value: T }>();
  useEffect(() => {
    if (!url) return;
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 15_000);
    fetch(url, { signal: controller.signal })
      .then(async (response) => {
        if (response.ok) {
          const value = (await response.json()) as T;
          if (!controller.signal.aborted) setResource({ url, value });
        }
      })
      .catch(() => {})
      .finally(() => clearTimeout(timeout));
    return () => {
      clearTimeout(timeout);
      controller.abort();
    };
  }, [url]);
  return resource?.url === url ? resource?.value : undefined;
}

type Tooltip = {
  id: string;
  anchor: HTMLButtonElement;
  name: string;
  description: string;
  pinned: boolean;
};
const TooltipContext = createContext<{
  active?: Tooltip;
  show: (tooltip: Tooltip) => void;
  close: (id?: string) => void;
  leave: (id: string) => void;
  cancelLeave: () => void;
} | null>(null);

export function LoadoutTooltips({ children }: { children: ReactNode }) {
  const [active, setActive] = useState<Tooltip>();
  const panel = useRef<HTMLSpanElement>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const cancelLeave = () => {
    if (timer.current !== null) clearTimeout(timer.current);
  };
  const close = (id?: string) =>
    setActive((value) => (id && value?.id !== id ? value : undefined));
  useEffect(
    () => () => {
      if (timer.current !== null) clearTimeout(timer.current);
    },
    [],
  );
  useLayoutEffect(() => {
    if (!active || !panel.current) return;
    const element = panel.current;
    const place = () => {
      if (!active.anchor.isConnected) {
        close(active.id);
        return;
      }
      const bounds = active.anchor.getBoundingClientRect();
      const gutter = 8;
      const width = element.offsetWidth;
      const height = element.offsetHeight;
      const left = Math.max(
        gutter,
        Math.min(
          bounds.left + (bounds.width - width) / 2,
          window.innerWidth - width - gutter,
        ),
      );
      const above = bounds.top - height - gutter;
      const below = bounds.bottom + gutter;
      const top =
        below + height <= window.innerHeight - gutter || above < gutter
          ? Math.max(
              gutter,
              Math.min(below, window.innerHeight - height - gutter),
            )
          : above;
      Object.assign(element.style, {
        left: `${left}px`,
        top: `${top}px`,
        visibility: "visible",
      });
    };
    const onEscape = (event: KeyboardEvent) => {
      if (event.key === "Escape") close(active.id);
    };
    const onOutside = (event: PointerEvent) => {
      const target = event.target as Node;
      if (!element.contains(target) && !active.anchor.contains(target))
        close(active.id);
    };
    place();
    document.addEventListener("keydown", onEscape);
    document.addEventListener("pointerdown", onOutside);
    window.addEventListener("scroll", place, true);
    window.addEventListener("resize", place);
    return () => {
      document.removeEventListener("keydown", onEscape);
      document.removeEventListener("pointerdown", onOutside);
      window.removeEventListener("scroll", place, true);
      window.removeEventListener("resize", place);
    };
  }, [active]);
  return (
    <TooltipContext.Provider
      value={{
        active,
        close,
        cancelLeave,
        show(tooltip) {
          cancelLeave();
          setActive(tooltip);
        },
        leave(id) {
          cancelLeave();
          timer.current = setTimeout(
            () =>
              setActive((value) => {
                if (
                  value?.id !== id ||
                  value.pinned ||
                  value.anchor.matches(":focus-visible")
                )
                  return value;
                return undefined;
              }),
            180,
          );
        },
      }}
    >
      {children}
      {active &&
        createPortal(
          <span
            ref={panel}
            className="loadout-tooltip-position"
            onPointerEnter={cancelLeave}
            onPointerLeave={() => {
              if (!active.pinned && !active.anchor.matches(":focus-visible"))
                close(active.id);
            }}
          >
            <EchoTooltip id={active.id} className="loadout-tooltip">
              <strong>{active.name}</strong>
              {active.description && <span>{active.description}</span>}
            </EchoTooltip>
          </span>,
          document.body,
        )}
    </TooltipContext.Provider>
  );
}

export function LoadoutTooltipButton({
  name,
  description,
  children,
  className,
}: {
  name: string;
  description: string;
  children: ReactNode;
  className?: string;
}) {
  const id = useId();
  const tooltip = useContext(TooltipContext);
  const open = (anchor: HTMLButtonElement, pinned = false) =>
    tooltip?.show({ id, anchor, name, description, pinned });
  const active = tooltip?.active?.id === id;
  return (
    <button
      type="button"
      className={className}
      aria-label={name}
      aria-describedby={active ? id : undefined}
      onPointerEnter={(event) => {
        if (event.pointerType === "mouse" && !active) open(event.currentTarget);
      }}
      onPointerLeave={() => tooltip?.leave(id)}
      onFocus={(event) => open(event.currentTarget)}
      onBlur={() => tooltip?.close(id)}
      onClick={(event) => {
        if (active && tooltip.active?.pinned) tooltip.close(id);
        else open(event.currentTarget, true);
      }}
    >
      {children}
    </button>
  );
}

function Icon({
  icon,
  label,
  badge,
  visibleName,
  detailLabel,
  className = "",
}: {
  icon?: LoadoutIcon | null;
  label: string;
  badge?: string;
  visibleName?: boolean;
  detailLabel?: string;
  className?: string;
}) {
  const [failed, setFailed] = useState<string>();
  const name = icon?.name ?? label;
  const title = badge ? `${badge} · ${name}` : name;
  return (
    <LoadoutTooltipButton
      name={title}
      description={icon?.description || detailLabel || ""}
      className={`loadout-icon ${className}`}
    >
      <span className="loadout-icon-art" aria-hidden="true">
        {icon?.image && failed !== icon.image ? (
          // eslint-disable-next-line @next/next/no-img-element
          <img
            src={icon.image}
            alt=""
            onError={() => setFailed(icon.image ?? undefined)}
          />
        ) : (
          <span>◇</span>
        )}
        {badge && <kbd>{badge}</kbd>}
      </span>
      {visibleName && <span className="loadout-icon-name">{name}</span>}
    </LoadoutTooltipButton>
  );
}

export function ChampionAbilityIcon({
  ability,
  abilityKey,
  visibleName = false,
  className,
}: {
  ability?: Ability | null;
  abilityKey: (typeof abilityKeys)[number];
  visibleName?: boolean;
  className?: string;
}) {
  const t = useTranslations("insights");
  const locale = useLocale();
  const cooldown = ability?.cooldown;
  const times = cooldown?.every((value) => value === cooldown[0])
    ? cooldown.slice(0, 1)
    : cooldown;
  const details = times
    ?.map((value) => value.toLocaleString(locale))
    .join(" / ");
  const icon =
    ability && details
      ? {
          ...ability,
          description: [
            ability.description,
            t("baseCooldown", { times: details }),
          ]
            .filter(Boolean)
            .join("\n"),
        }
      : ability;
  return (
    <Icon
      icon={icon}
      badge={abilityKey}
      label={t("unknownAbility")}
      visibleName={visibleName}
      className={className}
    />
  );
}

export function ChampionAbilities({
  abilities,
}: {
  abilities?: (Ability | null)[];
}) {
  const t = useTranslations("insights");
  return (
    <ul className="insights-abilities" aria-label={t("abilities")}>
      {abilityKeys.map((key, index) => (
        <li key={key}>
          <ChampionAbilityIcon
            ability={abilities?.[index]}
            abilityKey={key}
            visibleName
          />
        </li>
      ))}
    </ul>
  );
}

export function ChampionRunes({
  configuration,
  catalog,
  metrics,
}: {
  metrics?: ReactNode;
  configuration: RuneConfiguration;
  catalog?: RuneCatalog;
}) {
  const t = useTranslations("insights");
  const runes = resolveRuneConfiguration(configuration, catalog);
  const missing = (id?: number | null) =>
    id == null ? t("unknownRune") : t("unknownRuneId", { id });
  const groups = [
    {
      label: t("primaryRunes"),
      entries: runes.primaryRunes,
      className: "rune-primary",
    },
    {
      label: t("secondaryRunes"),
      entries: runes.secondaryRunes,
      className: "rune-secondary",
    },
  ];
  return (
    <div className="insights-rune">
      <div className="rune-heading">
        <Icon
          className="rune-keystone"
          icon={runes.keystone}
          label={missing(configuration.keystone)}
        />
        <strong>{runes.keystone?.name ?? t("unknownKeystone")}</strong>
        {metrics}
        <div className="rune-trees">
          <Icon
            icon={runes.primary}
            detailLabel={t("primaryRunes")}
            label={
              runes.primary
                ? t("primaryRunes")
                : missing(configuration.primaryStyle)
            }
          />
          <Icon
            icon={runes.secondary}
            detailLabel={t("secondaryRunes")}
            label={
              runes.secondary
                ? t("secondaryRunes")
                : missing(configuration.secondaryStyle)
            }
          />
        </div>
      </div>
      {groups.map(({ label, entries, className }) => (
        <div className={`rune-group ${className}`} key={className}>
          <span>{label}</span>
          <div role="group" aria-label={label}>
            {entries.map((rune) => (
              <Icon key={rune.id} icon={rune} label={missing(rune.id)} />
            ))}
            {!entries.length && <span aria-label={t("unknownRune")}>—</span>}
          </div>
        </div>
      ))}
      <div className="rune-group rune-shards">
        <span>{t("shardGroup")}</span>
        <div role="group" aria-label={t("shardGroup")}>
          {runes.shards.map(({ id, icon }, index) => (
            <Icon key={index} icon={icon} label={missing(id)} />
          ))}
        </div>
      </div>
      {!!runes.unknown.length && (
        <div className="rune-group">
          <span>{t("unknownSelections")}</span>
          <div>
            {runes.unknown.map((id) => (
              <Icon key={id} label={missing(id)} />
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
