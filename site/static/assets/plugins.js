// The shared plugins: a shelf of them, one plugin, the form that submits one, and the admin's review.
(function () {
  var shared = FlybackShared;
  var make = shared.make;
  var systems = { win: "Windows", osx: "macOS", linux: "Linux", any: "any system" };

  function list(words) {
    return words.length < 2 ? words.join("")
      : words.slice(0, -1).join(", ") + " and " + words[words.length - 1];
  }

  /** The first few module names, and how many more. */
  function moduleNames(modules) {
    var shown = modules.slice(0, 6).map(function (m) { return m.name; });
    return modules.length > 6 ? shown.join(", ") + " and " + (modules.length - 6) + " more" : list(shown);
  }

  function builtFor(plugin) {
    return list(plugin.builds.map(function (b) { return systems[b] || b; }));
  }

  function chips(words, into, reach) {
    var row = make("div", { class: "chips" });
    words.forEach(function (word) { row.appendChild(make("span", { class: reach ? "chip reach" : "chip" }, word)); });
    into.appendChild(row);
  }

  /** The plugin's own preview, linking to its page where href is given. */
  function frame(plugin, href) {
    var box = make(href ? "a" : "div", href ? { class: "frame", href: href, tabindex: "-1" } : { class: "frame" });
    box.appendChild(make("img", { src: plugin.preview, alt: "", loading: "lazy" }));
    return box;
  }

  /** Name, version and author: the lines every view of a plugin starts with. */
  function facts(plugin) {
    var row = make("div", { class: "facts" });
    row.appendChild(make("span", null, "Version " + plugin.version));
    if (plugin.versions > 1) row.appendChild(make("span", null, plugin.versions + " versions"));
    if (plugin.author) row.appendChild(make("span", null, "by " + plugin.author));
    row.appendChild(make("span", null, builtFor(plugin)));
    return row;
  }

  // ---- the shelf ----------------------------------------------------------

  function shelf() {
    var signed = false;
    var shelved = shared.shelf({ kind: "plugins", address: "shared-plugins.html", filters: ["tag", "platform", "module"], card: card });
    var state = shelved.state;

    function card(plugin) {
      var href = "plugin.html?id=" + plugin.id;
      var article = make("article", { class: "card plugin" + (plugin.published ? "" : " unpublished") });
      if (plugin.preview) article.appendChild(frame(plugin, href));

      var header = make("header");
      header.appendChild(make("a", { href: href }, plugin.name));
      if (!plugin.published) header.appendChild(make("span", { class: "badge" }, "Unpublished"));
      article.appendChild(header);

      var body = make("div", { class: "body" });
      body.appendChild(facts(plugin));
      body.appendChild(FlybackRatings.stars(plugin.rating));
      if (plugin.description) body.appendChild(make("p", null, plugin.description));
      if (plugin.adds.length) chips(plugin.adds, body, false);
      if (plugin.modules.length) body.appendChild(make("p", { class: "modules" }, moduleNames(plugin.modules)));
      if (plugin.tags.length) shared.tagged(plugin.tags, "shared-plugins.html", body);

      var foot = make("div", { class: "foot" });
      foot.appendChild(make("span", null, shared.day(plugin.submitted)));
      foot.appendChild(make("a", { class: "button small", href: plugin.file, download: plugin.fileName }, "Download"));
      body.appendChild(foot);
      if (signed) body.appendChild(shared.tools("plugins", plugin, plugin.name, shelved.load));

      article.appendChild(body);
      return article;
    }

    var row = document.getElementById("platforms");
    ["win", "osx", "linux"].forEach(function (platform) {
      var chip = make("button", { type: "button", class: "chip", "aria-pressed": String(platform === state.platform) }, systems[platform]);
      chip.addEventListener("click", function () {
        state.platform = state.platform === platform ? "" : platform;
        row.querySelectorAll(".chip").forEach(function (c) { c.setAttribute("aria-pressed", "false"); });
        chip.setAttribute("aria-pressed", String(state.platform === platform));
        shelved.restart();
      });
      row.appendChild(chip);
    });

    if (state.tag) {
      var tag = make("button", { type: "button", class: "chip", "aria-pressed": "true", title: "Show every tag" }, state.tag + " ×");
      tag.addEventListener("click", function () { state.tag = ""; tag.remove(); shelved.restart(); });
      row.appendChild(tag);
    }

    shared.admin().then(function (admin) {
      signed = admin.signedIn;
      shelved.load();
    });
  }

  // ---- one plugin ---------------------------------------------------------

  /** Everything the install dialog will show, before the package is downloaded. */
  function described(plugin, into) {
    var dl = make("dl", { class: "said" });

    function row(term, value) {
      dl.appendChild(make("dt", null, term));
      var dd = make("dd");
      if (typeof value === "string") dd.textContent = value;
      else dd.appendChild(value);
      dl.appendChild(dd);
    }

    if (plugin.tags.length) {
      var tags = make("div");
      shared.tagged(plugin.tags, "shared-plugins.html", tags);
      row("Tags", tags);
    }

    var adds = make("div");
    if (plugin.adds.length) chips(plugin.adds, adds, false);
    else adds.textContent = "Nothing it registers";
    row("Adds", adds);

    if (plugin.modules.length) {
      var modules = make("div", { class: "chips" });
      plugin.modules.forEach(function (m) { modules.appendChild(make("span", { class: "chip", title: m.id }, m.name)); });
      row("Modules", modules);
    } else if (plugin.adds.indexOf("modules") >= 0) {
      row("Modules", "Not listed: it was built before a plugin declared them");
    }

    var reaches = make("div");
    if (plugin.reaches.length) chips(plugin.reaches, reaches, true);
    else reaches.textContent = "Nothing outside Flyback that its code names";
    row("Reaches", reaches);

    row("Built for", builtFor(plugin));

    var contract = Object.keys(plugin.contract).sort().map(function (name) { return name + " " + plugin.contract[name]; });
    if (contract.length) row("Built against", contract.join(", "));

    row("Assembly", plugin.assembly);
    if (plugin.versions > 1) row("Versions", versions(plugin));
    if (plugin.signer) row("Signed by", make("code", { class: "hash" }, plugin.signer));
    row("SHA-256", make("code", { class: "hash" }, plugin.sha256));

    into.appendChild(dl);
  }

  /** Every published version of the plugin, each linking to its own page; filled in once the list arrives. */
  function versions(plugin) {
    var list = make("div", { class: "chips" });
    shared.read("plugins?assembly=" + encodeURIComponent(plugin.assembly)).then(function (found) {
      found.items.forEach(function (other) {
        list.appendChild(other.id === plugin.id
          ? make("span", { class: "chip", "aria-current": "true" }, other.version)
          : make("a", { class: "chip", href: "plugin.html?id=" + other.id, title: shared.day(other.submitted) }, other.version));
      });
    });
    return list;
  }

  function one(plugin, page, tools) {
    var text = make("div");
    text.appendChild(make("span", { class: "eyebrow" }, "Plugin"));
    text.appendChild(make("h1", null, plugin.name));
    if (plugin.description) text.appendChild(make("p", { class: "lede" }, plugin.description));

    var more = facts(plugin);
    shared.numbers(plugin, more);
    text.appendChild(more);
    if (plugin.published) text.appendChild(FlybackRatings.widget("plugin", plugin.id));

    var actions = make("div", { class: "actions" });
    actions.appendChild(make("a", { class: "button primary", href: plugin.file, download: plugin.fileName }, "Download"));
    actions.appendChild(make("a", { class: "button", href: "shared-plugins.html" }, "All plugins"));
    text.appendChild(actions);

    if (!plugin.published) text.appendChild(make("span", { class: "badge" }, "Unpublished"));
    text.appendChild(tools);

    var card = make("article", { class: "card" });
    card.appendChild(make("header", null, "What it says it does"));
    var body = make("div", { class: "body" });
    described(plugin, body);
    body.appendChild(make("p", { class: "quiet" },
      "Read from the package without running it. Flyback shows the same when the package is opened, and installs nothing until asked."));
    card.appendChild(body);

    var side = make("div", { class: "side" });
    if (plugin.preview) side.appendChild(frame(plugin));
    side.appendChild(card);

    page.replaceChildren(text, side);
  }

  // ---- submitting ---------------------------------------------------------

  function sent(answer, tell, received) {
    if (answer.status === "unchecked") {
      location.href = "plugin.html?id=" + answer.id;
      return true;
    }

    tell("Received. " + answer.name + " is listed once it has been reviewed.");
    var card = make("article", { class: "card" });
    card.appendChild(make("header", null, answer.name + " " + answer.version));
    var body = make("div", { class: "body" });
    if (answer.preview) body.appendChild(frame(answer));
    if (answer.description) body.appendChild(make("p", null, answer.description));
    described(answer, body);
    card.appendChild(body);
    received.replaceChildren(card);
    received.hidden = false;
  }

  var which = document.body.getAttribute("data-page");
  if (which === "plugins") shelf();
  else if (which === "plugin") shared.one({
    kind: "plugins",
    one: "plugin",
    title: " — Flyback",
    eyebrow: "Plugin",
    shelf: "shared-plugins.html",
    submit: "submit-plugin.html",
    called: function (plugin) { return plugin.fileName; },
    reading: "Received. Flyback is reading it without running it, then it waits for review. This page shows what it says as soon as it has been read.",
    draw: one,
  });
  else if (which === "submit-plugin") shared.submit({
    kind: "plugins",
    one: "plugin",
    file: "package",
    picked: shared.only(".fbkp", 64 * 1048576, "a plugin package", "package"),
    sent: sent,
  });
})();
