"use client";

/* eslint-disable @next/next/no-img-element -- Same-origin fixed-size image served by the cached asset proxy. */
import { useState } from "react";

import { championIconPath } from "./data-dragon";
import { useTranslations } from "next-intl";

export function ChampionIcon({
  championId,
  championName,
  size = 40,
}: {
  championId: number;
  championName: string;
  size?: 40 | 64 | 72 | 80;
}) {
  const t = useTranslations("common");
  const [failedSource, setFailedSource] = useState<string | null>(null);
  const source = championIconPath(championId);

  if (!source || failedSource === source) {
    return (
      <span
        className="champion-icon-fallback"
        style={size === 40 ? undefined : { width: size, height: size }}
        aria-hidden="true"
      >
        {championName.slice(0, 2).toUpperCase()}
      </span>
    );
  }

  return (
    <img
      alt={`${t("iconOf")} ${championName}`}
      className="champion-icon"
      height={size}
      onError={() => setFailedSource(source)}
      src={source}
      width={size}
    />
  );
}
