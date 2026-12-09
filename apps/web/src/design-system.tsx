import type {
  ButtonHTMLAttributes,
  HTMLAttributes,
  InputHTMLAttributes,
  ReactNode,
  SelectHTMLAttributes,
} from "react";

type CardVariant = "default" | "elevated" | "highlighted";
type ButtonVariant = "primary" | "secondary" | "ghost";
type BadgeVariant =
  | "neutral"
  | "success"
  | "warning"
  | "error"
  | "info"
  | "partial"
  | "insufficient";
type StatusVariant =
  "error" | "warning" | "information" | "success" | "partial" | "insufficient";
type ContainerSize = "narrow" | "standard" | "wide";
type AdSlotVariant =
  | "leaderboard"
  | "rail"
  | "inline"
  | "mobile"
  | "in-feed"
  | "rectangle";
type AdSlotPlacement = "leaderboard" | "in-feed" | "rectangle";

function cx(...values: Array<string | undefined | false>) {
  return values.filter(Boolean).join(" ");
}

export function Button({
  variant = "primary",
  loading = false,
  disabled,
  type = "button",
  children,
  className,
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: ButtonVariant;
  loading?: boolean;
}) {
  return (
    <button
      {...props}
      type={type}
      className={cx("ui-button", `ui-button--${variant}`, className)}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
    >
      {loading ? (
        <>
          <span className="ui-spinner" aria-hidden="true" />
          {children}
        </>
      ) : (
        children
      )}
    </button>
  );
}

export function Card({
  variant = "default",
  className,
  ...props
}: HTMLAttributes<HTMLDivElement> & { variant?: CardVariant }) {
  const variantClass =
    variant === "default" ? undefined : `ui-card--${variant}`;
  return <div {...props} className={cx("ui-card", variantClass, className)} />;
}

export function Badge({
  variant = "neutral",
  children,
  className,
  ...props
}: HTMLAttributes<HTMLSpanElement> & { variant?: BadgeVariant }) {
  return (
    <span
      {...props}
      className={cx("ui-badge", `ui-badge--${variant}`, className)}
    >
      {children}
    </span>
  );
}

export function StatCard({
  label,
  value,
  description,
  icon,
  className,
}: {
  label: ReactNode;
  value: ReactNode;
  description?: ReactNode;
  icon?: ReactNode;
  className?: string;
}) {
  return (
    <dl className={cx("ui-stat-card", className)}>
      {icon ? <span className="ui-stat-card__icon" aria-hidden="true">{icon}</span> : null}
      <dt className="ui-stat-card__label">{label}</dt>
      <dd className="ui-stat-card__value">{value}</dd>
      {description ? (
        <dd className="ui-stat-card__description">{description}</dd>
      ) : null}
    </dl>
  );
}

export type EchoIconName =
  | "swords"
  | "trophy"
  | "skull"
  | "stopwatch"
  | "flame"
  | "handshake";

export function EchoIcon({
  name,
  size = 24,
}: {
  name: EchoIconName;
  size?: number;
}) {
  const common = {
    width: size,
    height: size,
    viewBox: "0 0 24 24",
    fill: "none",
    stroke: "currentColor",
    strokeWidth: 1.8,
    strokeLinecap: "round" as const,
    strokeLinejoin: "round" as const,
    "aria-hidden": true,
  };
  if (name === "swords") {
    return (
      <svg {...common}>
        <path d="m14.5 5.5 4-4 1.5 1.5-4 4" />
        <path d="m3 21 8.5-8.5M5 3l8.5 8.5M3 3l8.5 8.5M14.5 18.5 21 12" />
        <path d="m17 3 4 4M7 17l-4 4M17 21l-4-4" />
      </svg>
    );
  }
  if (name === "trophy") {
    return (
      <svg {...common}>
        <path d="M8 21h8M12 17v4M6 3h12v5a6 6 0 0 1-12 0V3Z" />
        <path d="M6 5H3v2a4 4 0 0 0 4 4M18 5h3v2a4 4 0 0 1-4 4" />
      </svg>
    );
  }
  if (name === "skull") {
    return (
      <svg {...common}>
        <path d="M12 3a7 7 0 0 0-7 7c0 2.6 1.4 4.6 3.5 5.8V19h7v-3.2A7 7 0 0 0 19 10a7 7 0 0 0-7-7Z" />
        <path d="M9 19v2h6v-2M9 10h.01M15 10h.01M9.5 13.5a3 3 0 0 0 5 0" />
      </svg>
    );
  }
  if (name === "stopwatch") {
    return (
      <svg {...common}>
        <circle cx="12" cy="13" r="7" />
        <path d="M12 10v3l2 1M9 2h6M12 2v4M18 7l1.5-1.5" />
      </svg>
    );
  }
  if (name === "flame") {
    return (
      <svg {...common}>
        <path d="M12 22c4 0 7-2.8 7-7 0-3.2-2-5.4-4.7-8.2.1 2.5-1 3.8-2 4.7.1-3.2-1.1-5.8-3.4-8.5C8.7 7.5 5 10.5 5 15c0 4.2 3 7 7 7Z" />
      </svg>
    );
  }
  return (
    <svg {...common}>
      <path d="M7 11 3.5 8.5a1.8 1.8 0 0 1 2-3l5.4 3.2" />
      <path d="m17 11 3.5-2.5a1.8 1.8 0 0 0-2-3l-5.4 3.2" />
      <path d="M6 12.5 9.5 16a3 3 0 0 0 4.2 0l4.8-4.8a1.8 1.8 0 0 0-2.5-2.5l-3.2 3.1" />
      <path d="m6 12.5-1.4 1.4a1.8 1.8 0 0 0 2.5 2.5l1.1-1.1M18 12.5l1.4 1.4a1.8 1.8 0 0 1-2.5 2.5l-1.1-1.1" />
    </svg>
  );
}

export function StatusMessage({
  variant,
  title,
  children,
  className,
  ...props
}: Omit<HTMLAttributes<HTMLDivElement>, "title"> & {
  variant: StatusVariant;
  title: ReactNode;
  children: ReactNode;
}) {
  return (
    <div
      {...props}
      className={cx("ui-status", `ui-status--${variant}`, className)}
      role={variant === "error" ? "alert" : "status"}
    >
      <span className="ui-status__title">{title}</span>
      {children}
    </div>
  );
}

export function SectionHeader({
  title,
  titleId,
  description,
  action,
  className,
}: {
  title: ReactNode;
  titleId?: string;
  description?: ReactNode;
  action?: ReactNode;
  className?: string;
}) {
  return (
    <header className={cx("ui-section-header", className)}>
      <div>
        <h2 id={titleId}>{title}</h2>
        {description ? <p>{description}</p> : null}
      </div>
      {action ? <div>{action}</div> : null}
    </header>
  );
}

export function LoadingState({
  message,
  className,
}: {
  message: ReactNode;
  className?: string;
}) {
  return (
    <div
      className={cx("ui-loading", className)}
      role="status"
      aria-live="polite"
    >
      <span className="ui-spinner" aria-hidden="true" />
      <span>{message}</span>
    </div>
  );
}

export function EmptyState({
  title,
  description,
  action,
  className,
}: {
  title: ReactNode;
  description: ReactNode;
  action?: ReactNode;
  className?: string;
}) {
  return (
    <div className={cx("ui-empty", className)}>
      <h3>{title}</h3>
      <p>{description}</p>
      {action}
    </div>
  );
}

export function Divider(props: HTMLAttributes<HTMLHRElement>) {
  return <hr {...props} className={cx("ui-divider", props.className)} />;
}

export function Container({
  size = "standard",
  className,
  ...props
}: HTMLAttributes<HTMLDivElement> & { size?: ContainerSize }) {
  const sizeClass = size === "standard" ? undefined : `ui-container--${size}`;
  return (
    <div {...props} className={cx("ui-container", sizeClass, className)} />
  );
}

export function AdSlot({
  variant = "inline",
  placement,
  enabled = false,
  reserve = false,
  reservedHeight,
  label = "Espacio publicitario",
  className,
}: {
  variant?: AdSlotVariant;
  placement?: AdSlotPlacement;
  enabled?: boolean;
  reserve?: boolean;
  reservedHeight?: number | string;
  label?: ReactNode;
  className?: string;
}) {
  if (!enabled && !reserve) return null;

  const slotVariant = placement ?? variant;

  return (
    <aside
      className={cx(
        "ad-slot",
        `ad-slot--${slotVariant}`,
        !enabled && "ad-slot--reserved",
        className,
      )}
      aria-label={enabled ? String(label) : undefined}
      aria-hidden={enabled ? undefined : true}
      data-ad-slot={slotVariant}
      data-ad-placement={placement}
      style={reservedHeight === undefined ? undefined : { minHeight: reservedHeight }}
    >
      {enabled ? <span>{label}</span> : null}
    </aside>
  );
}

export function EchoButton(
  props: ButtonHTMLAttributes<HTMLButtonElement> & {
    variant?: ButtonVariant;
    loading?: boolean;
  },
) {
  return <Button {...props} />;
}

export function EchoCard(
  props: HTMLAttributes<HTMLDivElement> & { variant?: CardVariant },
) {
  return <Card {...props} />;
}

export function EchoBadge(
  props: HTMLAttributes<HTMLSpanElement> & { variant?: BadgeVariant },
) {
  return <Badge {...props} />;
}

export function EchoSearch({
  label,
  className,
  ...props
}: InputHTMLAttributes<HTMLInputElement> & { label: string }) {
  return (
    <label className={cx("echo-search", className)}>
      <span className="sr-only">{label}</span>
      <span className="echo-search__icon" aria-hidden="true">
        ⌕
      </span>
      <input {...props} type="search" placeholder={props.placeholder ?? label} />
    </label>
  );
}

export function EchoSelect({
  label,
  children,
  className,
  ...props
}: SelectHTMLAttributes<HTMLSelectElement> & {
  label: string;
  children: ReactNode;
}) {
  return (
    <label className={cx("echo-select", className)}>
      <span className="sr-only">{label}</span>
      <select {...props}>{children}</select>
    </label>
  );
}

export function EchoAvatar({
  src,
  alt,
  size = "player",
  className,
}: {
  src?: string | null;
  alt: string;
  size?: "player" | "champion" | "compact";
  className?: string;
}) {
  return (
    <span className={cx("echo-avatar", "echo-avatar--" + size, className)}>
      {src ? (
        // eslint-disable-next-line @next/next/no-img-element
        <img src={src} alt={alt} />
      ) : (
        <span aria-hidden="true">{alt[0] ?? "?"}</span>
      )}
    </span>
  );
}

export function EchoKpi({
  label,
  value,
  icon,
  className,
}: {
  label: ReactNode;
  value: ReactNode;
  icon?: ReactNode;
  className?: string;
}) {
  return (
    <dl className={cx("echo-kpi", className)}>
      {icon ? <span className="echo-kpi__icon" aria-hidden="true">{icon}</span> : null}
      <dd>{value}</dd>
      <dt>{label}</dt>
    </dl>
  );
}

export function EchoWinRate({
  value,
  label = "Win rate",
  className,
}: {
  value: number;
  label?: string;
  className?: string;
}) {
  const bounded = Math.max(0, Math.min(100, value));
  return (
    <div className={cx("echo-win-rate", className)} aria-label={label + ": " + bounded + "%"}>
      <svg viewBox="0 0 100 100" aria-hidden="true">
        <circle className="echo-win-rate__track" cx="50" cy="50" r="42" />
        <circle
          className="echo-win-rate__value"
          cx="50"
          cy="50"
          r="42"
          pathLength="100"
          strokeDasharray={bounded + " 100"}
        />
      </svg>
      <strong>{bounded}%</strong>
      <span>{label}</span>
    </div>
  );
}

export function EchoMatchRow({
  result,
  champion,
  metadata,
  kda,
  items,
  action,
  className,
}: {
  result: ReactNode;
  champion: ReactNode;
  metadata?: ReactNode;
  kda?: ReactNode;
  items?: ReactNode;
  action?: ReactNode;
  className?: string;
}) {
  return (
    <article className={cx("echo-match-row", className)}>
      <div className="echo-match-row__result">{result}</div>
      <div className="echo-match-row__champion">{champion}</div>
      <div className="echo-match-row__meta">{metadata}</div>
      {kda ? <strong className="echo-match-row__kda">{kda}</strong> : null}
      {items ? <div className="echo-match-row__items">{items}</div> : null}
      {action ? <div className="echo-match-row__action">{action}</div> : null}
    </article>
  );
}

export function EchoChampionRow({
  name,
  games,
  winRate,
  image,
  className,
}: {
  name: ReactNode;
  games: ReactNode;
  winRate: number;
  image?: ReactNode;
  className?: string;
}) {
  const bounded = Math.max(0, Math.min(100, winRate));
  return (
    <div className={cx("echo-champion-row", className)}>
      <div className="echo-champion-row__image">{image}</div>
      <div className="echo-champion-row__copy">
        <strong>{name}</strong>
        <span>{games}</span>
        <span className="echo-champion-row__bar" aria-label={bounded + "% win rate"}>
          <span style={{ width: bounded + "%" }} />
        </span>
      </div>
      <strong className="echo-champion-row__rate">{bounded}% WR</strong>
    </div>
  );
}

export function EchoTooltip({
  children,
  className,
  ...props
}: HTMLAttributes<HTMLSpanElement>) {
  return (
    <span {...props} role="tooltip" className={cx("echo-tooltip", className)}>
      {children}
    </span>
  );
}

export function EchoSkeleton({
  className,
  ...props
}: HTMLAttributes<HTMLSpanElement>) {
  return <span {...props} aria-hidden="true" className={cx("echo-skeleton", className)} />;
}

export function EchoErrorState({
  title,
  children,
  className,
}: {
  title: ReactNode;
  children: ReactNode;
  className?: string;
}) {
  return (
    <StatusMessage variant="error" title={title} className={className}>
      {children}
    </StatusMessage>
  );
}
