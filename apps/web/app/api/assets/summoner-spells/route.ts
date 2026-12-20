import { loadSummonerSpells, loadoutVersion } from "@/src/loadout-assets";

export async function GET(request: Request) {
  const params = new URL(request.url).searchParams;
  const patch = params.get("patch") ?? "";
  const locale = params.get("locale");
  const language = locale === "en" || locale === "pt-BR" ? locale : "es";
  if (!/^\d{1,3}\.\d{1,3}$/.test(patch))
    return new Response(null, { status: 400 });
  try {
    const version = await loadoutVersion(patch);
    if (!version) return new Response(null, { status: 404 });
    return Response.json(await loadSummonerSpells(version, language), {
      headers: {
        "Cache-Control": "public, max-age=86400, stale-if-error=604800",
      },
    });
  } catch {
    return new Response(null, { status: 503 });
  }
}
