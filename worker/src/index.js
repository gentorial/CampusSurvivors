const CORS_HEADERS = {
  "access-control-allow-origin": "*",
  "access-control-allow-methods": "GET, POST, OPTIONS",
  "access-control-allow-headers": "content-type",
};

function json(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: {
      "content-type": "application/json; charset=utf-8",
      "cache-control": "no-store",
      ...CORS_HEADERS,
    },
  });
}

export default {
  async fetch(request, env) {
    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: CORS_HEADERS });
    }

    const url = new URL(request.url);

    try {
      if (url.pathname === "/runs" && request.method === "GET") {
        const rawLimit = Number(url.searchParams.get("limit"));
        const limit = Number.isInteger(rawLimit) && rawLimit > 0 ? Math.min(rawLimit, 200) : 50;
        const { results } = await env.DB.prepare(
          "SELECT id, name, ms FROM runs ORDER BY ms ASC, id ASC LIMIT ?1"
        ).bind(limit).all();
        return json({ runs: results });
      }

      if (url.pathname === "/runs" && request.method === "POST") {
        let body;
        try {
          body = await request.json();
        } catch {
          return json({ error: "invalid json" }, 400);
        }

        const name = typeof body?.name === "string" ? body.name.trim() : "";
        const ms = Math.round(Number(body?.ms));
        if (!name || !Number.isFinite(ms) || ms <= 0) {
          return json({ error: "invalid name or ms" }, 400);
        }

        const inserted = await env.DB.prepare(
          "INSERT INTO runs (name, ms) VALUES (?1, ?2) RETURNING id, name, ms"
        ).bind(name, ms).first();

        const rankRow = await env.DB.prepare(
          "SELECT COUNT(*) AS rank FROM runs WHERE ms < ?1 OR (ms = ?1 AND id <= ?2)"
        ).bind(inserted.ms, inserted.id).first();

        return json({
          id: inserted.id,
          name: inserted.name,
          ms: inserted.ms,
          rank: rankRow?.rank ?? 1,
        }, 201);
      }

      return json({ error: "not found" }, 404);
    } catch (err) {
      console.error(JSON.stringify({
        message: "worker request failed",
        method: request.method,
        path: url.pathname,
        error: err instanceof Error ? err.message : String(err),
      }));
      return json({ error: "internal error" }, 500);
    }
  },
};
