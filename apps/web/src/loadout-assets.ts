import {
  championCatalogUrl,
  dataDragonLocale,
  dataDragonOrigin,
} from "./data-dragon";
import type {
  Ability,
  LoadoutIcon,
  RuneCatalog,
  RuneTree,
} from "./champion-loadout";
import shards from "./stat-shards.json";

type Locale = keyof typeof shards.catalog;
type CatalogDescription = {
  name?: unknown;
  description?: unknown;
  cooldown?: unknown;
  maxrank?: unknown;
  image?: { group?: unknown; full?: unknown };
};
type RuneEntry = {
  id?: unknown;
  name?: unknown;
  icon?: unknown;
  longDesc?: unknown;
  shortDesc?: unknown;
};
type TreeEntry = RuneEntry & { slots?: { runes?: RuneEntry[] }[] };
const versionPattern = /^\d{1,3}\.\d{1,3}\.\d{1,7}$/;
const patchPattern = /^\d{1,3}\.\d{1,3}$/;
const assetPattern = /^[a-z0-9_-]+\.png$/i;
const entities: Record<string, string> = {
  amp: "&",
  lt: "<",
  gt: ">",
  quot: '"',
  apos: "'",
  nbsp: " ",
};

export function descriptionText(raw: unknown): string {
  if (typeof raw !== "string") return "";
  const text = raw
    .slice(0, 8000)
    .replace(/<(script|style)\b[^>]*>[\s\S]*?<\/\1\s*>/gi, "")
    .replace(/<br\s*\/?\s*>/gi, "\n")
    .replace(/<[^>]*>/g, "")
    .replace(
      /&(#x[\da-f]+|#\d+|amp|lt|gt|quot|apos|nbsp);/gi,
      (match, entity: string) => {
        if (!entity.startsWith("#"))
          return entities[entity.toLowerCase()] ?? match;
        const hex = entity[1].toLowerCase() === "x";
        const value = Number.parseInt(entity.slice(hex ? 2 : 1), hex ? 16 : 10);
        return value > 0 &&
          value <= 0x10ffff &&
          !(value >= 0xd800 && value <= 0xdfff)
          ? String.fromCodePoint(value)
          : "";
      },
    )
    .trim();
  return /\{\{|\}\}|@[a-z][\w.:%* -]*@|<(?:[a-z!/]|\?)/i.test(text) ? "" : text;
}

export function versionForPatch(
  patch: string,
  versions: unknown,
): string | undefined {
  if (!patchPattern.test(patch) || !Array.isArray(versions)) return undefined;
  return versions.find(
    (value): value is string =>
      typeof value === "string" &&
      versionPattern.test(value) &&
      value.startsWith(patch + "."),
  );
}

export function loadoutImageUrl(
  kind: string,
  version: string,
  path: string,
): string | null {
  if (kind === "rune") {
    const valid =
      /^perk-images\/(?:Styles\/(?:[a-z0-9_-]+\/){0,5}[a-z0-9_-]+\.png|StatMods\/[a-z0-9_-]+\.png)$/i;
    return valid.test(path) ? dataDragonOrigin + "/cdn/img/" + path : null;
  }
  return (kind === "passive" || kind === "spell") &&
    versionPattern.test(version) &&
    assetPattern.test(path)
    ? `${dataDragonOrigin}/cdn/${version}/img/${kind}/${path}`
    : null;
}

function imagePath(
  kind: string,
  version: string,
  path: unknown,
): string | null {
  if (typeof path !== "string" || !loadoutImageUrl(kind, version, path))
    return null;
  return (
    "/api/assets/loadout-icon?" +
    new URLSearchParams({ kind, path, ...(kind === "rune" ? {} : { version }) })
  );
}

async function dragonJson(url: string) {
  const response = await fetch(url, {
    next: { revalidate: 86_400 },
    signal: AbortSignal.timeout(4500),
    redirect: "error",
  });
  if (!response.ok) throw new Error("Data Dragon unavailable");
  return response.json();
}

export async function loadoutVersion(patch: string) {
  if (!patchPattern.test(patch)) return undefined;
  return versionForPatch(
    patch,
    await dragonJson(dataDragonOrigin + "/api/versions.json"),
  );
}

export async function loadAbilities(
  version: string,
  locale: Locale,
  championId: string,
): Promise<(Ability | null)[]> {
  const catalog = (await dragonJson(championCatalogUrl(version, locale))) as {
    data?: Record<string, { key?: string; id?: string }>;
  };
  const id = Object.values(catalog.data ?? {}).find(
    (champion) => champion.key === championId,
  )?.id;
  if (!id || !/^[a-z][a-z0-9]{0,40}$/i.test(id)) return [];
  const url = `${dataDragonOrigin}/cdn/${version}/data/${dataDragonLocale(locale)}/champion/${id}.json`;
  const detail = (await dragonJson(url)) as {
    data?: Record<
      string,
      { passive?: CatalogDescription; spells?: CatalogDescription[] }
    >;
  };
  const champion = detail.data?.[id];
  const format = (
    entry: CatalogDescription | undefined,
    kind: "passive" | "spell",
  ): Ability | null => {
    const name = descriptionText(entry?.name);
    if (!name) return null;
    const cooldown: unknown = entry?.cooldown;
    const validCooldown =
      kind === "spell" &&
      Array.isArray(cooldown) &&
      cooldown.length >= 1 &&
      cooldown.length <= 6 &&
      cooldown.length === entry?.maxrank &&
      cooldown.every(
        (rank) => typeof rank === "number" && Number.isFinite(rank) && rank > 0,
      );
    return {
      name,
      description: descriptionText(entry?.description),
      ...(validCooldown ? { cooldown: cooldown as number[] } : {}),
      image:
        entry?.image?.group === kind
          ? imagePath(kind, version, entry.image.full)
          : null,
    };
  };
  return [
    format(champion?.passive, "passive"),
    ...[0, 1, 2, 3].map((i) => format(champion?.spells?.[i], "spell")),
  ];
}

export type SummonerSpellCatalogEntry = LoadoutIcon & {
  id: number;
  cooldown?: number;
};

export async function loadSummonerSpells(
  version: string,
  locale: Locale,
): Promise<SummonerSpellCatalogEntry[]> {
  const response = (await dragonJson(
    `${dataDragonOrigin}/cdn/${version}/data/${dataDragonLocale(locale)}/summoner.json`,
  )) as {
    data?: Record<
      string,
      {
        key?: string;
        name?: string;
        description?: string;
        cooldown?: number[];
        image?: { group?: string; full?: string };
      }
    >;
  };
  return Object.values(response.data ?? [])
    .flatMap((entry) => {
      const id = Number(entry.key);
      const name = descriptionText(entry.name);
      const image =
        entry.image?.group === "spell"
          ? imagePath("spell", version, entry.image.full)
          : null;
      if (!Number.isSafeInteger(id) || id < 1 || !name || !image) return [];
      const cooldown =
        Array.isArray(entry.cooldown) &&
        entry.cooldown.length > 0 &&
        Number.isFinite(entry.cooldown[0]) &&
        entry.cooldown[0] > 0
          ? entry.cooldown[0]
          : undefined;
      return [
        {
          id,
          name,
          description: descriptionText(entry.description),
          image,
          ...(cooldown ? { cooldown } : {}),
        },
      ];
    })
    .sort((a, b) => a.id - b.id);
}

export async function loadRunes(
  version: string,
  locale: Locale,
): Promise<RuneCatalog> {
  const url = `${dataDragonOrigin}/cdn/${version}/data/${dataDragonLocale(locale)}/runesReforged.json`;
  const entries = (await dragonJson(url)) as TreeEntry[];
  const format = (entry: RuneEntry): (LoadoutIcon & { id: number })[] => {
    const name = descriptionText(entry.name);
    return Number.isSafeInteger(entry.id) && Number(entry.id) > 0 && name
      ? [
          {
            id: Number(entry.id),
            name,
            description:
              descriptionText(entry.longDesc) ||
              descriptionText(entry.shortDesc),
            image: imagePath("rune", version, entry.icon),
          },
        ]
      : [];
  };
  const trees: RuneTree[] = entries.flatMap((entry) =>
    format(entry).map((tree) => ({
      ...tree,
      slots: (entry.slots ?? []).map((slot) =>
        (slot.runes ?? []).flatMap(format),
      ),
    })),
  );
  return { trees, shards: loadStatShards(version, locale) };
}

export function loadStatShards(
  version: string,
  locale: Locale,
): RuneCatalog["shards"] {
  const historical =
    version === "15.21.1" ? shards.historical[version][locale] : undefined;
  if (!historical && !shards.verifiedVersions.includes(version)) return {};
  return Object.fromEntries(
    Object.entries(shards.catalog[locale]).map(([id, shard]) => [
      id,
      {
        name: shard.name,
        description:
          id === "5010" || id === "5013"
            ? (historical?.[id] ?? shard.description)
            : shard.description,
        image: imagePath("rune", version, shard.path),
      },
    ]),
  );
}
