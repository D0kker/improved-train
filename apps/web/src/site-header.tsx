"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useLocale, useTranslations } from "next-intl";
import { useState } from "react";
import { localePreferenceCookie, locales, type Locale } from "./i18n/locales";

export function SiteHeader({
  actionLabel,
  actionHref = "/",
  onLocaleChange,
  navigationItems = [],
}: {
  actionLabel?: string;
  actionHref?: string;
  onLocaleChange?: (locale: Locale) => void;
  navigationItems?: Array<{ label: string; href: string }>;
}) {
  const pathname = usePathname();
  const locale = useLocale() as Locale;
  const t = useTranslations("common");
  const [menuOpen, setMenuOpen] = useState(false);

  function changeLocale(nextLocale: Locale) {
    document.cookie = localePreferenceCookie(
      nextLocale,
      window.location.protocol,
    );
    if (onLocaleChange) onLocaleChange(nextLocale);
    else window.location.reload();
  }

  const sidebarItems = [
    { label: t("home"), href: "/", icon: "⌂" },
    { label: t("tierList"), href: "/tier-list", icon: "◈" },
    ...navigationItems.map((item, index) => ({
      ...item,
      icon: ["◷", "♧", "◈", "⚔"][index] ?? "•",
    })),
  ];

  return (
    <header className="topbar">
      <nav className="topbar-navigation" aria-label={t("navigation")}>
        <Link
          className="wordmark"
          href="/"
          aria-label={`PROJECT ECHO — ${t("home")}`}
          onClick={() => setMenuOpen(false)}
        >
          <span className="wordmark-icon" aria-hidden="true">
            E
          </span>
          <span>PROJECT ECHO</span>
        </Link>

        <button
          className="topbar-menu-toggle"
          type="button"
          aria-expanded={menuOpen}
          aria-controls="site-navigation"
          aria-label={t("navigation")}
          onClick={() => setMenuOpen((open) => !open)}
        >
          <span aria-hidden="true">☰</span>
        </button>

        <div
          id="site-navigation"
          className={`site-navigation${menuOpen ? " is-open" : ""}`}
        >
          <Link href="/" onClick={() => setMenuOpen(false)}>
            {t("home")}
          </Link>
          <Link
            href="/tier-list"
            aria-current={pathname === "/tier-list" ? "page" : undefined}
            onClick={() => setMenuOpen(false)}
          >
            {t("tierList")}
          </Link>
          {navigationItems.map((item) => (
            <Link
              key={`${item.href}:${item.label}`}
              href={item.href}
              onClick={() => setMenuOpen(false)}
            >
              {item.label}
            </Link>
          ))}
        </div>

        <div className="topbar-actions">
          <Link className="global-search-control" href={actionHref}>
            <span aria-hidden="true">⌕</span>
            <span>{actionLabel ?? t("search")}</span>
          </Link>
          <label className="locale-control">
            <span className="sr-only">{t("language")}</span>
            <select
              aria-label={t("language")}
              value={locale}
              onChange={(event) => changeLocale(event.target.value as Locale)}
            >
              {locales.map((item) => (
                <option key={item} value={item}>
                  {item === "es"
                    ? "Español"
                    : item === "en"
                      ? "English"
                      : "Português (Brasil)"}
                </option>
              ))}
            </select>
          </label>
          <span
            className="global-user-avatar"
            aria-label={t("profileIconUnavailable")}
          >
            <span aria-hidden="true">◉</span>
          </span>
        </div>
      </nav>
      <aside
        className="global-sidebar"
        aria-label={t("navigation") + " lateral"}
      >
        <nav>
          {sidebarItems.map((item) => (
            <Link
              key={item.href + item.label}
              href={item.href}
              className={pathname === item.href ? "is-active" : undefined}
              aria-current={pathname === item.href ? "page" : undefined}
              aria-label={item.label}
              title={item.label}
            >
              <span aria-hidden="true">{item.icon}</span>
              <span className="sr-only">{item.label}</span>
            </Link>
          ))}
        </nav>
      </aside>
    </header>
  );
}
