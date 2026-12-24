---
name: website
description: Use when a code change touches anything the website in site/ describes - shortcuts, toolbar buttons, module or port names, presets, text-language syntax, CLI commands and flags, settings tabs, recording formats, the plugin contract or supported platforms - so the site edit lands in the same commit.
---

# Keep the website in step

The website in `site/` (the home page, the tutorials page and the tutorials under it; served at https://flybackmodular.app/ by the Worker, which `.github/workflows/worker.yml` deploys on push to main) must stay accurate. Any change to functionality it describes gets the matching site edit in the same commit: shortcuts, toolbar buttons, module/port names, presets, text-language syntax, CLI commands and flags, settings tabs, recording formats, supported platforms.

After a user-visible change, grep `site/layouts/` for the affected names and fix the prose.

## How the site is built

Hugo builds it (ADR-0222): `hugo server --source site` previews it with live reload, and `worker/build-assets.sh` builds it into what the Worker serves. A file in `site/` is not a page a browser can open.

- `site/layouts/baseof.html` is what every page shares: the `<head>`, the toolbar and the footer (`layouts/_partials/`). Change them there, once.
- A page is two files: `site/content/<page>.md`, its front matter (title, description, `nav` for the toolbar's current section, `share` for the `og:` tags, `styles`, `scripts`, `page` for the body's `data-page`), and `site/layouts/<page>.html`, its body (the home page's is `home.html`). Bodies are templates, since Hugo refuses HTML content files by default; a comment in one is `{{/* */}}`, as an HTML comment is dropped.
- `site/static/` is copied as it is: `assets/` (scripts, page stylesheets, pictures, audio), the sitemap and Google's verification file. `site/assets/site.css` is the one template among the stylesheets.
- Links between pages stay relative (`presets.html`, not an address); the layout works out `../` for a page a folder down.

The tutorials page is the channel's tutorial videos embedded from YouTube and nothing else; one player and a playlist beside it. A video goes on it once it is posted, as one more `<li>` in `.playlist` (its YouTube id, a `data-slug` that becomes its `#` link, a title, a length and a `data-blurb`); `assets/tutorials.js` does the rest, and a scenario in `Website.feature` checks the entries. The backlog is `docs/handoff/youtube-videos.md`.

The Worker serves the whole built site: the website and the preset site's own pages (`admin.html`, `preset.html`, `plugin.html`, `shared-plugins.html`, `submit.html`, `submit-plugin.html`) sit together, and a page that needs the API calls it relatively. Link between pages relatively (`presets.html`, not an address). `worker/build-assets.sh` builds what the Worker serves and `worker/dev.sh` serves it. `presets.html` is the shelf: it lists the shipped presets from `stills/index.json` and the shared ones from the API. Its script and styles (`assets/presets.js`, `presets.css`, `ratings.js`) live in `site/static/assets/`, and so do those of the other preset pages. What the pages of presets, plugins and packs have in common (a shelf with its search and pages, one thing's page, the submit form, the admin's buttons and lists) is written once in `assets/shared.js`, which each of them lists first in its `scripts`; a change to one of these goes there, not into one page's script. The specs open these pages through `SitePage`, which runs every script the built page loads under Node on the stand-in document in `tests/Flyback.Specs/Support/site-page.mjs`. It has only the DOM the pages use: a page that reaches for more gets it added there. GitHub Pages holds only the redirect in `deploy/pages/`; a page's canonical and `og:` URLs name `flybackmodular.app`.

- The tutorials' `.fbks` snippets and `data-patch` diagrams must still build. Check them with `flyback-cli check` and by opening them in the app, since the app loads plugins (`hsv` is ambiguous there and needs `color.hsv`) and the CLI does not.
- If the UI changes visibly, a full-window screenshot in `site/static/assets/shots` it stales goes on `.claude/skills/site-screenshots/stale.md` for a retake session of its own; a canvas-only shot is retaken in the same commit (see the `site-screenshots` skill).
- **Never draw a module, a socket or a wire in HTML, CSS or SVG.** The canvas is the only thing that knows what one looks like, and a second drawing of it goes stale the moment a module gains a glyph, a skin or a state (ADR-0119). A patch on the site is a photograph of a real one: `SHOT_DIR=<somewhere> ./tests/Flyback.Editor.Tests/bin/Release/net11.0/Flyback.Editor.Tests.exe -method "*PatchShotTests*"`, then webp at quality 88. Add a patch to `PatchShotTests` rather than drawing it.
- The plugin guide is `docs/plugin-guide.md`, and the language reference `docs/language.md`: Hugo mounts both from `docs/` and renders them as `docs/plugin-guide.html` and `docs/language.html` (`site/layouts/_markup/` maps their fences and links), so they stay plain Markdown that reads on GitHub too. Edit it for any change to `src/Flyback.Plugins/IFlybackPlugin.cs` (registry methods), the audio/MIDI/secret/assistant interfaces, `NodeDef`/`PortSpec`/`ExtraField`, `Emitter` state calls (cells, planes, delay lines), `PluginHost`/`ModuleCatalog` refusal rules, `PluginProject` in Flyback.Editor.Desktop.csproj, or the shipped plugin names it cites.
- The platforms the site claims for downloads must match what `.github/workflows/release.yml` and the Dockerfile's default RIDS actually publish (currently win-x64, osx-arm64, linux-x64).
- Site colors live in `site/assets/site.css`'s `:root`: the grounds, the text and the accent are filled from the Phosphor scheme (`src/Flyback.Ui/Controls/Schemes/phosphor.json`), the editor's default,, as is every page's `theme-color`, so a scheme change reaches the site with nothing to edit. The family colors are `Colors.cs`'s and the code colors `Flyback.xshd`'s. Pages and other stylesheets use `var()` only; the scenario "The website takes its colors from one place" checks the built site.
- A preset's track on the site changes with the preset (see the `site-audio-tracks` skill).

Site changes are not changelog entries. American spelling applies.
