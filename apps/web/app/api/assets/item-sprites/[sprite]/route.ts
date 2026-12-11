import { dataDragonVersion } from "@/src/data-dragon";

export async function GET(
  request: Request,
  context: { params: Promise<{ sprite: string }> },
) {
  const { sprite } = await context.params;
  if (!/^item\d{1,2}\.png$/.test(sprite))
    return new Response(null, { status: 404 });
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
      `https://ddragon.leagueoflegends.com/cdn/${version}/img/sprite/${sprite}`,
      { next: { revalidate: 604800 }, signal: AbortSignal.timeout(5000) },
    );
    if (!response.ok || response.headers.get("content-type") !== "image/png")
      return new Response(null, { status: 404 });
    const reader = response.body?.getReader();
    if (!reader) return new Response(null, { status: 404 });
    const chunks: Uint8Array[] = [];
    let size = 0;
    while (true) {
      const { done, value } = await reader.read();
      if (done) break;
      size += value.length;
      if (size > 1048576) {
        await reader.cancel();
        return new Response(null, { status: 404 });
      }
      chunks.push(value);
    }
    const body = new Uint8Array(size);
    let offset = 0;
    for (const chunk of chunks) {
      body.set(chunk, offset);
      offset += chunk.length;
    }
    return new Response(body, {
      headers: {
        "Content-Type": "image/png",
        "Cache-Control": "public, max-age=86400, stale-if-error=604800",
        "X-Content-Type-Options": "nosniff",
      },
    });
  } catch {
    return new Response(null, { status: 404 });
  }
}
