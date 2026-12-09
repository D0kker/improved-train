import { championCatalogUrl, dataDragonVersion } from "@/src/data-dragon";

type Entry = { key?: unknown; name?: unknown };

export async function GET(request: Request) {
  const requested = new URL(request.url).searchParams.get("locale");
  const locale = requested === "en" || requested === "pt-BR" ? requested : "es";
  try {
    const response = await fetch(
      championCatalogUrl(
        dataDragonVersion(process.env.DATA_DRAGON_VERSION),
        locale,
      ),
      { next: { revalidate: 86_400 } },
    );
    if (!response.ok) throw new Error("catalog unavailable");
    const body = (await response.json()) as { data?: Record<string, Entry> };
    const names: Record<string, string> = {};
    for (const entry of Object.values(body.data ?? {})) {
      if (
        typeof entry.key === "string" &&
        /^[1-9]\d{0,4}$/.test(entry.key) &&
        typeof entry.name === "string" &&
        entry.name.trim()
      )
        names[entry.key] = entry.name;
    }
    return Response.json(names, {
      headers: {
        "Cache-Control": "public, max-age=86400, stale-if-error=604800",
      },
    });
  } catch {
    return new Response(null, { status: 503 });
  }
}
