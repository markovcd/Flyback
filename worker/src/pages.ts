import type { Env } from "./env";
import { findPlugin } from "./plugins";
import { findPreset } from "./presets";

/** The pages that show one shared preset or plugin, by the id in their query. */
export const ITEM_PAGES: Record<string, { find: (env: Env, id: string) => Promise<ItemRow | null>; suffix: string }> = {
  "/preset.html": { find: findPreset, suffix: " — Flyback Presets" },
  "/plugin.html": { find: findPlugin, suffix: " — Flyback" },
};

interface ItemRow {
  id: string;
  name: string;
  description: string | null;
  status?: string;
  published: number;
}

/**
 * A preset's or plugin's page, with the status and head a search engine reads: 404 for
 * an id the site has never kept, noindex for one nobody else may see yet, and otherwise
 * its own title, description and canonical address, which the page's script fills in too late for a crawler.
 */
export async function itemPage(request: Request, env: Env, url: URL): Promise<Response> {
  const page = ITEM_PAGES[url.pathname]!;
  const served = await env.ASSETS.fetch(new Request(new URL(url.pathname, url), request));
  if (!served.ok) return served;

  const id = url.searchParams.get("id");
  const row = id ? await page.find(env, id) : null;
  if (!row) return new Response(served.body, { status: 404, headers: served.headers });

  if (row.status !== "checked" || row.published !== 1) {
    const hidden = new Response(served.body, served);
    hidden.headers.set("X-Robots-Tag", "noindex");
    return hidden;
  }

  const canonical = `https://${url.host}${url.pathname}?id=${encodeURIComponent(row.id)}`;
  const description = row.description?.trim();
  let head = `<link rel="canonical" href="${escape(canonical)}">`;
  if (description) head += `<meta name="description" content="${escape(description)}">`;

  return new HTMLRewriter()
    .on("title", { element: (e) => void e.setInnerContent(row.name + page.suffix) })
    .on('meta[name="description"]', { element: (e) => void (description && e.remove()) })
    .on("head", { element: (e) => void e.append(head, { html: true }) })
    .transform(served);
}

const escape = (text: string): string =>
  text.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
