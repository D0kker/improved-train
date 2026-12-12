export const abilityKeys = ["P", "Q", "W", "E", "R"] as const;

export type LoadoutIcon = {
  name: string;
  description: string;
  image: string | null;
};
export type Ability = LoadoutIcon & { cooldown?: number[] };
export type RuneTree = LoadoutIcon & {
  id: number;
  slots: (LoadoutIcon & { id: number })[][];
};
export type RuneCatalog = {
  trees: RuneTree[];
  shards: Record<string, LoadoutIcon>;
};
export type RuneConfiguration = {
  primaryStyle: number | null;
  secondaryStyle: number | null;
  keystone: number | null;
  selections: number[];
  statShards: (number | null)[];
};

export function resolveRuneConfiguration(
  configuration: RuneConfiguration,
  catalog?: RuneCatalog,
) {
  const primary = catalog?.trees?.find(
    (tree) => tree.id === configuration.primaryStyle,
  );
  const secondary =
    configuration.secondaryStyle === configuration.primaryStyle
      ? undefined
      : catalog?.trees?.find(
          (tree) => tree.id === configuration.secondaryStyle,
        );
  const keystone = primary?.slots[0]?.find(
    (rune) => rune.id === configuration.keystone,
  );
  const observed = new Set(configuration.selections);
  if (configuration.keystone !== null) observed.delete(configuration.keystone);
  const chosen = (tree?: RuneTree) =>
    (tree?.slots ?? [])
      .slice(1)
      .flatMap((slot) => slot.filter((rune) => observed.delete(rune.id)));
  const primaryRunes = chosen(primary);
  const secondaryRunes = chosen(secondary);
  return {
    primary,
    secondary,
    keystone,
    primaryRunes,
    secondaryRunes,
    unknown: [...observed],
    shards: [0, 1, 2].map((index) => {
      const id = configuration.statShards[index];
      return { id, icon: id == null ? undefined : catalog?.shards?.[id] };
    }),
  };
}
