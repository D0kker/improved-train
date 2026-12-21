const rolePattern = /^(ALL|TOP|JUNGLE|MIDDLE|BOTTOM|UTILITY|UNKNOWN)$/;
export function tierListReturnHref(query: string): string {
  const input = new URLSearchParams(query);
  const safe = new URLSearchParams();
  for (const key of [
    "role",
    "patch",
    "queueId",
    "region",
    "search",
    "view",
    "sort",
    "order",
  ]) {
    const value = input.get(key);
    if (!value) continue;
    if (
      (key === "role" && rolePattern.test(value)) ||
      (key === "patch" && /^(\d{1,3}\.\d{1,3}|unknown)$/.test(value)) ||
      (key === "queueId" && /^\d{1,6}$/.test(value)) ||
      (key === "region" && /^[a-z]{2,5}\d?$/.test(value)) ||
      (key === "search" && value.length <= 100) ||
      (key === "view" && /^(table|grid)$/.test(value)) ||
      (key === "sort" &&
        /^(rank|name|role|tier|winRate|wilson|games)$/.test(value)) ||
      (key === "order" && /^(asc|desc)$/.test(value))
    )
      safe.set(key, value);
  }
  return `/tier-list${safe.size ? `?${safe}` : ""}`;
}
export function championInsightsHref(
  championId: number,
  role: string,
  context: {
    patch: string | null;
    queueId: number | null;
    region: string | null;
  },
  filters: Record<string, string>,
): string {
  const params = new URLSearchParams({
    role,
    patch: context.patch ?? "unknown",
  });
  if (context.queueId !== null) params.set("queueId", String(context.queueId));
  if (context.region) params.set("region", context.region);
  const back = tierListReturnHref(
    new URLSearchParams(filters).toString(),
  ).split("?")[1];
  if (back) params.set("back", back);
  return `/champions/${championId}?${params}`;
}
