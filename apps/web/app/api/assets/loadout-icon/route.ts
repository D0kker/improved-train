import { loadoutImageUrl } from "@/src/loadout-assets";

export async function GET(request: Request) {
  const params = new URL(request.url).searchParams;
  const url = loadoutImageUrl(
    params.get("kind") ?? "",
    params.get("version") ?? "",
    params.get("path") ?? "",
  );
  if (!url) return new Response(null, { status: 404 });
  try {
    const response = await fetch(url, {
      next: { revalidate: 604800 },
      signal: AbortSignal.timeout(4500),
      redirect: "error",
    });
    if (!response.ok || response.headers.get("content-type") !== "image/png")
      return new Response(null, { status: 404 });
    return new Response(response.body, {
      headers: {
        "Content-Type": "image/png",
        "X-Content-Type-Options": "nosniff",
        "Cache-Control": "public, max-age=86400, stale-if-error=604800",
      },
    });
  } catch {
    return new Response(null, { status: 503 });
  }
}
