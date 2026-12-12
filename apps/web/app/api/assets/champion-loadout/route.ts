import {
  loadAbilities,
  loadoutVersion,
  loadRunes,
  loadStatShards,
} from "@/src/loadout-assets";

export async function GET(request: Request) {
  const params = new URL(request.url).searchParams;
  const patch = params.get("patch") ?? "";
  const lang = params.get("locale");
  const locale = lang === "en" || lang === "pt-BR" ? lang : "es";
  const id = params.get("championId");
  if (
    !/^\d{1,3}\.\d{1,3}$/.test(patch) ||
    (id !== null && !/^[1-9]\d{0,4}$/.test(id))
  )
    return new Response(null, { status: 400 });
  try {
    const version = await loadoutVersion(patch);
    if (!version) return new Response(null, { status: 404 });
    const data = id
      ? await loadAbilities(version, locale, id)
      : await loadRunes(version, locale).catch(() => null);
    if (data === null) {
      const shards = loadStatShards(version, locale);
      return Response.json(
        { trees: [], shards },
        { headers: { "Cache-Control": "no-store" } },
      );
    }
    return Response.json(data, {
      headers: {
        "Cache-Control": "public, max-age=86400, stale-if-error=604800",
      },
    });
  } catch {
    return new Response(null, { status: 503 });
  }
}
