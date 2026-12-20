import { ChampionInsightsPage } from "./insights-page";
import { tierListReturnHref } from "@/src/champion-insights-navigation";
import "../../tier-list/tier-list.css";
import "./insights.css";
export default async function Page({
  params,
  searchParams,
}: {
  params: Promise<{ championId: string }>;
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const [{ championId }, query] = await Promise.all([params, searchParams]);
  const filters = Object.fromEntries(
    Object.entries(query).filter(
      (entry): entry is [string, string] => typeof entry[1] === "string",
    ),
  );
  return (
    <ChampionInsightsPage
      key={championId}
      championId={championId}
      filters={filters}
      backHref={tierListReturnHref(
        filters.back ?? new URLSearchParams(filters).toString(),
      )}
    />
  );
}
