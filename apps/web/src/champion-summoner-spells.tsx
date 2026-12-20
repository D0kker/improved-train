"use client";

import { useEffect, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { LoadoutTooltipButton } from "./champion-loadout-view";
import { Card, EmptyState, SectionHeader } from "./design-system";

export type SummonerSpellsSection = {
  firstSpellId: number;
  secondSpellId: number;
  pickRate: number;
  winRate: number;
}[];
type Spell = {
  id: number;
  name: string;
  description: string;
  image: string;
  cooldown?: number;
};

export function ChampionSummonerSpells({
  spells,
  patch,
}: {
  spells?: SummonerSpellsSection;
  patch?: string | null;
}) {
  const t = useTranslations("insights");
  const tier = useTranslations("tierList");
  const locale = useLocale();
  const [catalog, setCatalog] = useState<Spell[]>([]);
  useEffect(() => {
    if (!patch) return;
    const controller = new AbortController();
    fetch(
      `/api/assets/summoner-spells?${new URLSearchParams({ patch, locale })}`,
      { signal: controller.signal },
    )
      .then((response) =>
        response.ok ? (response.json() as Promise<Spell[]>) : [],
      )
      .then((result) => {
        if (!controller.signal.aborted)
          setCatalog(Array.isArray(result) ? result : []);
      })
      .catch(() => {
        if (!controller.signal.aborted) setCatalog([]);
      });
    return () => controller.abort();
  }, [locale, patch]);
  const byId = new Map(catalog.map((spell) => [spell.id, spell]));
  const percent = (value: number) =>
    `${value.toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;
  return (
    <Card className="insights-panel summoner-spells-panel">
      <SectionHeader title={t("summonerSpells")} />
      {spells?.length ? (
        <ol className="summoner-spells-list">
          {spells.map((entry) => (
            <li key={`${entry.firstSpellId}:${entry.secondSpellId}`}>
              <div className="summoner-spells-icons">
                {[entry.firstSpellId, entry.secondSpellId].map((id) => {
                  const spell = byId.get(id);
                  return (
                    <LoadoutTooltipButton
                      key={id}
                      name={spell?.name ?? t("unknownSpell", { id })}
                      description={[
                        spell?.description,
                        spell?.cooldown
                          ? t("baseCooldown", { times: spell.cooldown })
                          : "",
                      ]
                        .filter(Boolean)
                        .join("\n")}
                      className="summoner-spell-icon"
                    >
                      {spell?.image ? (
                        // eslint-disable-next-line @next/next/no-img-element
                        <img src={spell.image} alt="" />
                      ) : (
                        <span aria-hidden="true">◇</span>
                      )}
                    </LoadoutTooltipButton>
                  );
                })}
              </div>
              <span className="summoner-spell-pick">
                <strong>{percent(entry.pickRate)}</strong>
                <small>{t("pickRate")}</small>
              </span>
              <span className="summoner-spell-win">
                <strong>{percent(entry.winRate)}</strong>
                <small>{tier("winRate")}</small>
              </span>
            </li>
          ))}
        </ol>
      ) : (
        <EmptyState title={t("summonerSpellsEmpty")} description="" />
      )}
    </Card>
  );
}
