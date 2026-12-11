import { dataDragonVersion } from "@/src/data-dragon";

type Entry = {
  name?: unknown;
  tags?: unknown;
  image?: {
    sprite?: unknown;
    x?: unknown;
    y?: unknown;
    w?: unknown;
    h?: unknown;
  };
};

export async function GET(request: Request) {
  const requested = new URL(request.url).searchParams.get("locale");
  const locale =
    requested === "en" ? "en_US" : requested === "pt-BR" ? "pt_BR" : "es_MX";
  const requestedVersion = new URL(request.url).searchParams.get("version");
  if (
    requestedVersion !== null &&
    !/^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(requestedVersion)
  )
    return new Response(null, { status: 400 });
  const version = dataDragonVersion(
    requestedVersion ?? process.env.DATA_DRAGON_VERSION,
  );
  try {
    const response = await fetch(
      `https://ddragon.leagueoflegends.com/cdn/${version}/data/${locale}/item.json`,
      { next: { revalidate: 86400 }, signal: AbortSignal.timeout(5000) },
    );
    if (!response.ok) throw new Error("catalog unavailable");
    const body = (await response.json()) as { data?: Record<string, Entry> };
    const items: Record<
      string,
      { name: string; sprite: string; x: number; y: number; isBoots?: true }
    > = {};
    for (const [id, value] of Object.entries(body.data ?? {})) {
      const image = value.image;
      if (
        /^[1-9]\d{0,4}$/.test(id) &&
        typeof value.name === "string" &&
        value.name.trim() &&
        image &&
        typeof image.sprite === "string" &&
        /^item\d{1,2}\.png$/.test(image.sprite) &&
        Number.isInteger(image.x) &&
        Number.isInteger(image.y) &&
        Number(image.x) >= 0 &&
        Number(image.x) <= 432 &&
        Number(image.y) >= 0 &&
        Number(image.y) <= 432 &&
        image.w === 48 &&
        image.h === 48
      ) {
        items[id] = {
          name: value.name,
          sprite: image.sprite,
          x: Number(image.x),
          y: Number(image.y),
          ...(Array.isArray(value.tags) && value.tags.includes("Boots")
            ? { isBoots: true }
            : {}),
        };
      }
    }
    return Response.json(items, {
      headers: {
        "Cache-Control": "public, max-age=86400, stale-if-error=604800",
      },
    });
  } catch {
    return new Response(null, { status: 503 });
  }
}
