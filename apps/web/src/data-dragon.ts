const championIdPattern = /^[1-9]\d{0,4}$/;
const versionPattern = /^\d+\.\d+\.\d+$/;

export const defaultDataDragonVersion = "16.17.1";

export function dataDragonVersion(value?: string): string {
  return value && versionPattern.test(value) ? value : defaultDataDragonVersion;
}

export function championIconPath(championId: number): string | null {
  const value = String(championId);
  return championIdPattern.test(value)
    ? `/api/assets/champions/${value}`
    : null;
}

export const dataDragonOrigin = "https://ddragon.leagueoflegends.com";

export function dataDragonLocale(locale: "es" | "en" | "pt-BR") {
  return { es: "es_MX", en: "en_US", "pt-BR": "pt_BR" }[locale];
}

export function championCatalogUrl(
  version: string,
  locale: "es" | "en" | "pt-BR" = "en",
): string {
  const language = dataDragonLocale(locale);
  return `https://ddragon.leagueoflegends.com/cdn/${dataDragonVersion(version)}/data/${language}/champion.json`;
}

export function championImageUrl(
  version: string,
  assetId: string,
): string | null {
  if (!/^[A-Za-z][A-Za-z0-9]+$/.test(assetId)) return null;
  return `https://ddragon.leagueoflegends.com/cdn/${dataDragonVersion(version)}/img/champion/${assetId}.png`;
}

export function profileIconPath(id?: number | null): string | null {
  return Number.isInteger(id) && id! >= 0 && id! <= 99999
    ? `/api/assets/profile-icons/${id}`
    : null;
}
export function profileIconUrl(version: string, id: number): string | null {
  return profileIconPath(id)
    ? `https://ddragon.leagueoflegends.com/cdn/${dataDragonVersion(version)}/img/profileicon/${id}.png`
    : null;
}
