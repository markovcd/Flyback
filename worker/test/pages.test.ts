import { createExecutionContext, env } from "cloudflare:test";
import { describe, expect, it } from "vitest";
import worker from "../src/index";
import { admin, ask, published, submit } from "./site";

describe("a preset's page", () => {
  it("is 404 for an id the site never kept, or none, so a crawler does not take it for a page", async () => {
    expect((await ask("/preset.html?id=nothing-here")).status).toBe(404);
    expect((await ask("/preset.html")).status).toBe(404);
    expect((await ask("/plugin.html?id=nothing-here")).status).toBe(404);
  });

  it("carries the preset's own title, description and canonical address in the page as served", async () => {
    const id = await published("Drone <night>", { description: 'A slow "drone".' });

    const page = await ask(`/preset.html?id=${id}&from=shelf`);
    expect(page.status).toBe(200);
    expect(page.headers.get("X-Robots-Tag")).toBeNull();
    const html = await page.text();
    expect(html).toContain("<title>Drone &lt;night&gt; — Flyback Presets</title>");
    expect(html).toContain(`<link rel="canonical" href="https://flyback.test/preset.html?id=${id}">`);
    expect(html).toContain('<meta name="description" content="A slow &quot;drone&quot;.">');
  });

  it("asks not to be indexed while the preset waits for its check or is unpublished", async () => {
    const { id } = (await (await submit()).json()) as { id: string };
    const waiting = await ask(`/preset.html?id=${id}`);
    expect(waiting.status).toBe(200);
    expect(waiting.headers.get("X-Robots-Tag")).toBe("noindex");
    expect(await waiting.text()).not.toContain("canonical");

    const shown = await published("Rain");
    expect((await admin(`/api/v1/admin/presets/${shown}`, "PATCH", { published: false })).status).toBe(200);
    expect((await ask(`/preset.html?id=${shown}`)).headers.get("X-Robots-Tag")).toBe("noindex");
  });
});

describe("plain HTTP", () => {
  const plain = async (address: string) =>
    worker.fetch(new Request(address), env, createExecutionContext());

  it("is sent to the same address over HTTPS, so each page has one address", async () => {
    const answer = await plain("http://flyback.test/tour.html?a=1");
    expect(answer.status).toBe(301);
    expect(answer.headers.get("Location")).toBe("https://flyback.test/tour.html?a=1");
  });

  it("is still served on the machine the site is tried on", async () => {
    expect((await plain("http://localhost:8787/")).status).toBe(200);
  });
});
