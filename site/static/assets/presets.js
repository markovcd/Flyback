// The presets page: the shelf of shipped and shared presets,
// one shared preset, the form that submits one, and admin sign-in, reports and letters.
(function () {
  var shared = FlybackShared;
  var make = shared.make;

  /** The web viewer playing the preset's file, which a play does not count as a download; back is the preset's page unless given. */
  function inBrowser(preset, back) {
    return "viewer/?file=" + encodeURIComponent(preset.file + "?count=false")
      + "&name=" + encodeURIComponent(preset.fileName)
      + "&title=" + encodeURIComponent(preset.name)
      + "&back=" + encodeURIComponent(back || "preset.html?id=" + preset.id);
  }

  /** The web editor opened on the preset's file, which does not count as a download either. */
  function inEditor(preset) {
    return "editor/?file=" + encodeURIComponent(preset.file + "?count=false")
      + "&name=" + encodeURIComponent(preset.fileName)
      + "&title=" + encodeURIComponent(preset.name);
  }

  /** What a shared preset needs that the web viewer and editor lack, in a few words, or null where they open it. */
  function lacking(preset) {
    var lacks = preset.lacks;
    if (!lacks) return null;

    return lacks.said || "Needs modules a browser lacks";
  }

  /** The still, with the loop playing over it while pointed at. */
  function frame(preset, href) {
    var box = make(href ? "a" : "div", href ? { class: "frame", href: href, tabindex: "-1" } : { class: "frame" });
    var media = preset.media;

    if (media.still) box.appendChild(make("img", { src: media.still, alt: "", loading: "lazy" }));
    else box.appendChild(make("span", { class: "waiting" },
      media.state === "failed" ? "No picture" : media.state === "done" ? "Sound only" : "Rendering soon"));

    if (media.loop) {
      var video = null;
      var start = function () {
        if (!video) {
          video = make("video", { src: media.loop, muted: "", loop: "", playsinline: "", preload: "auto" });
          video.muted = true;
          box.appendChild(video);
        }
        var played = video.play();
        if (played && played.catch) played.catch(function () {});
      };
      var stop = function () { if (video) video.pause(); };
      if (href) {
        box.addEventListener("mouseenter", start);
        box.addEventListener("mouseleave", stop);
      } else {
        start();
      }
    }

    return box;
  }

  // ---- the shelf ----------------------------------------------------------

  /** The web viewer playing a shipped preset, and back to the shelf as it was left. */
  function played(entry) {
    return "viewer/?preset=" + encodeURIComponent(entry.name)
      + "&back=" + encodeURIComponent("presets.html" + location.search);
  }

  /** A shipped preset, drawn as a shared one is, and marked as built in. */
  function shippedCard(entry) {
    var href = played(entry);
    var article = make("article", { class: "card preset" });

    var box = make("a", { class: "frame", href: href, tabindex: "-1" });
    if (entry.file) box.appendChild(make("img", { src: "stills/" + encodeURIComponent(entry.file), alt: "", loading: "lazy" }));
    else box.appendChild(make("span", { class: "waiting" }, entry.still === "soundOnly" ? "Sound only" : "No picture"));
    article.appendChild(box);

    var header = make("header");
    header.appendChild(make("a", { href: href }, entry.name));
    header.appendChild(make("span", { class: "badge built-in" }, "Built in"));
    article.appendChild(header);

    var body = make("div", { class: "body" });
    if (entry.author) body.appendChild(make("span", { class: "by" }, "by " + entry.author));
    if (entry.description) body.appendChild(make("p", null, entry.description));
    if (entry.tags && entry.tags.length) shared.tagged(entry.tags, "presets.html", body);

    var buttons = make("span", { class: "buttons" });
    buttons.appendChild(make("a", { class: "button small", href: "editor/?preset=" + encodeURIComponent(entry.name) }, "Edit"));
    buttons.appendChild(make("a", { class: "button small", href: href }, "Play"));

    var foot = make("div", { class: "foot" });
    foot.appendChild(make("span", null, "Ships with Flyback"));
    foot.appendChild(buttons);
    body.appendChild(foot);

    article.appendChild(body);
    return article;
  }

  /** The presets this build ships, from the index its stills were drawn with; none where it has no stills. */
  function shippedPresets() {
    return fetch("stills/index.json").then(function (r) {
      if (!r.ok) throw new Error();
      return r.json();
    }).then(function (index) {
      return index.presets.filter(function (entry) { return entry.kind !== "blank"; });
    }).catch(function () { return []; });
  }

  function shelf() {
    var run = document.getElementById("shared");
    var runs = document.getElementById("shipped");
    var signed = false;
    var shipped = [];
    var sharedShown = 0;
    var shippedShown = 0;

    var shelved = shared.shelf({
      kind: "presets",
      address: "presets.html",
      filters: ["tag"],
      card: card,
      changed: showShipped,
      found: function (found) {
        sharedShown = found ? found.items.length : 0;
        if (found) document.getElementById("shared-count").textContent = String(found.total);
        run.hidden = sharedShown === 0;
        settle();
      },
    });
    var state = shelved.state;

    function settle() {
      document.getElementById("empty").hidden = sharedShown + shippedShown > 0;
    }

    function card(preset) {
      var href = "preset.html?id=" + preset.id;
      var article = make("article", { class: "card preset" + (preset.published ? "" : " unpublished") });
      article.appendChild(frame(preset, href));

      var header = make("header");
      header.appendChild(make("a", { href: href }, preset.name));
      if (!preset.published) header.appendChild(make("span", { class: "badge" }, "Unpublished"));
      article.appendChild(header);

      var body = make("div", { class: "body" });
      if (preset.author) body.appendChild(make("span", { class: "by" }, "by " + preset.author));
      body.appendChild(FlybackRatings.stars(preset.rating));
      if (preset.description) body.appendChild(make("p", null, preset.description));
      if (preset.tags.length) shared.tagged(preset.tags, "presets.html", body);

      var lacks = lacking(preset);
      if (lacks) body.appendChild(make("span", { class: "lacks", title: lacks + ": download it to open it in Flyback." }, lacks));

      var foot = make("div", { class: "foot" });
      var buttons = make("span", { class: "buttons" });
      if (!lacks) {
        buttons.appendChild(make("a", { class: "button small", href: inEditor(preset) }, "Edit"));
        buttons.appendChild(make("a", { class: "button small", href: inBrowser(preset, "presets.html" + location.search) }, "Play"));
      }
      buttons.appendChild(make("a", { class: "button small", href: preset.file, download: preset.fileName }, "Download"));

      foot.appendChild(make("span", null, shared.day(preset.submitted)));
      foot.appendChild(buttons);
      body.appendChild(foot);

      if (signed) body.appendChild(shared.tools("presets", preset, preset.name, function () { tags(); shelved.load(); }, { rename: true }));

      article.appendChild(body);
      return article;
    }

    /** Whether a shipped preset has every word searched for and the tag picked, as the API matches a shared one. */
    function matches(entry) {
      var text = [entry.name, entry.author || "", entry.description || ""].join("\n").toLowerCase();
      var words = state.q.toLowerCase().split(/\s+/).filter(Boolean);

      return words.every(function (word) { return text.indexOf(word) >= 0; })
        && (!state.tag || (entry.tags || []).indexOf(state.tag) >= 0);
    }

    /**
     * The shipped presets that match, a run under each of the editor's headings, the
     * editor's runs reversed so the showcases lead; each run keeps the index's name order.
     */
    function showShipped() {
      var found = [];

      shipped.filter(matches).forEach(function (entry) {
        var run = found.filter(function (r) { return r.heading === entry.heading; })[0];
        if (!run) found.push(run = { heading: entry.heading, entries: [] });
        run.entries.push(entry);
      });

      found.reverse();

      runs.replaceChildren.apply(runs, found.map(function (run) {
        var section = make("section", { class: "run" });
        var title = make("h2", null, "BUILT IN · " + run.heading);
        title.appendChild(make("small", null, String(run.entries.length)));

        var cards = make("div", { class: "shelf" });
        run.entries.forEach(function (entry) { cards.appendChild(shippedCard(entry)); });

        section.appendChild(title);
        section.appendChild(cards);
        return section;
      }));

      shippedShown = found.length;
      settle();
    }

    /** The tags the shared presets and the shipped ones carry, the most used first. */
    function tags() {
      shared.read("tags").catch(function () { return []; }).then(function (all) {
        var counts = {};
        all.forEach(function (t) { counts[t.tag] = t.count; });
        shipped.forEach(function (entry) {
          (entry.tags || []).forEach(function (tag) { counts[tag] = (counts[tag] || 0) + 1; });
        });

        var ranked = Object.keys(counts).sort(function (a, b) {
          return counts[b] - counts[a] || (a < b ? -1 : a > b ? 1 : 0);
        }).slice(0, 60);

        var row = document.getElementById("tags");
        row.replaceChildren();
        ranked.forEach(function (tag) {
          var chip = make("button", { type: "button", class: "chip", "aria-pressed": String(tag === state.tag) }, tag);
          chip.appendChild(make("small", null, String(counts[tag])));
          chip.addEventListener("click", function () {
            state.tag = state.tag === tag ? "" : tag;
            row.querySelectorAll(".chip").forEach(function (c) {
              c.setAttribute("aria-pressed", String(c.firstChild.textContent === state.tag));
            });
            shelved.restart();
          });
          row.appendChild(chip);
        });
      });
    }

    Promise.all([shared.admin(), shippedPresets()]).then(function (ready) {
      signed = ready[0].signedIn;
      shipped = ready[1];
      tags();
      shelved.load();
      showShipped();
    });
  }

  // ---- one preset -----------------------------------------------------------

  function one(preset, page, tools) {
    var picture = make("div");
    picture.appendChild(frame(preset, null));

    var text = make("div");
    text.appendChild(make("span", { class: "eyebrow" }, "Preset"));
    text.appendChild(make("h1", null, preset.name));
    if (!preset.published) text.appendChild(make("span", { class: "badge" }, "Unpublished"));
    if (preset.description) text.appendChild(make("p", { class: "lede" }, preset.description));

    var facts = make("div", { class: "facts" });
    if (preset.author) facts.appendChild(make("span", null, "by " + preset.author));
    shared.numbers(preset, facts);
    text.appendChild(facts);
    if (preset.published) text.appendChild(FlybackRatings.widget("preset", preset.id));

    if (preset.tags.length) {
      var tagged = make("div", { style: "margin-top: 16px" });
      shared.tagged(preset.tags, "presets.html", tagged);
      text.appendChild(tagged);
    }

    var actions = make("div", { class: "actions" });
    actions.appendChild(make("a", { class: "button primary", href: preset.file, download: preset.fileName }, "Download"));
    var lacks = lacking(preset);
    if (!lacks) {
      actions.appendChild(make("a", { class: "button", href: inBrowser(preset) }, "Play in your browser"));
      actions.appendChild(make("a", { class: "button", href: inEditor(preset) }, "Edit in your browser"));
    }
    actions.appendChild(make("a", { class: "button", href: "presets.html" }, "All presets"));
    text.appendChild(actions);
    if (lacks) text.appendChild(make("p", { class: "lacks" }, lacks + ", which Flyback in a browser does not have: download it to open it in Flyback."));

    text.appendChild(tools);

    if (preset.media.audio && preset.media.peaks) {
      var track = make("article", { class: "card track" });
      track.appendChild(make("header", null, "Listen"));
      var player = make("div", { class: "player", "data-peaks": preset.media.peaks.join(",") });
      player.appendChild(make("audio", { controls: "", preload: "none", src: preset.media.audio }));
      var body = make("div", { class: "body" });
      body.appendChild(player);
      track.appendChild(body);
      text.appendChild(track);
    }

    page.replaceChildren(picture, text);
    document.body.appendChild(make("script", { src: "assets/site.js" }));
  }

  // ---- submitting -----------------------------------------------------------

  /** What the chosen patch says of itself, shown before it is sent. */
  function picked(chosen, tell) {
    var said = document.getElementById("said");
    said.hidden = true;
    if (!chosen) return;

    function show(id, value) {
      var node = document.getElementById(id);
      node.textContent = value || "Nothing said";
      node.classList.toggle("quiet", !value);
    }

    if (/\.fbkb$/i.test(chosen.name)) {
      tell("A bundle is read when it arrives, so what it says shows on its page.");
      return;
    }

    chosen.text().then(function (text) {
      var patch = JSON.parse(text);
      if (!patch || !Array.isArray(patch.Nodes)) throw new Error();
      show("said-description", patch.Description);
      show("said-author", patch.Author);
      show("said-tags", (patch.Tags || []).join(", "));
      said.hidden = false;
    }).catch(function () {
      tell("That file is not a Flyback patch.", true);
    });
  }

  // ---- signing in ----------------------------------------------------------

  function signIn() {
    var form = document.getElementById("sign-in");
    var inside = document.getElementById("signed-in");
    var tell = shared.teller(document.getElementById("status"));
    var reports = document.getElementById("reports");
    var letters = document.getElementById("letters");
    var packs = document.getElementById("packs");

    function show(signed) {
      form.hidden = signed;
      inside.hidden = !signed;
      reports.hidden = !signed;
      letters.hidden = !signed;
      packs.hidden = !signed;
      if (signed) {
        FlybackPacks.list(packs);
        FlybackReports.list(reports);
        FlybackLetters.list(letters);
      }
    }

    // Where Cloudflare Access is the sign-in, this page is only reached signed in, and signing out is Access's.
    var access = false;

    shared.admin().then(function (state) {
      access = !!state.access;
      if (!state.enabled) {
        document.getElementById("admin-lede").textContent = access
          ? "Admin mode is off. Set ACCESS_TEAM_DOMAIN and ACCESS_AUD on the Worker to turn it on."
          : "Admin mode is off. Set Site__Admin__User and Site__Admin__Password in the container's configuration to turn it on.";
        return;
      }
      show(state.signedIn);
      if (access && !state.signedIn) {
        form.hidden = true;
        document.getElementById("admin-lede").textContent = "Sign in through Cloudflare Access: open this page again.";
      }
    });

    form.addEventListener("submit", function (e) {
      e.preventDefault();
      var enter = document.getElementById("enter");
      enter.disabled = true;
      tell("");

      shared.send("admin/session", "POST", { user: form.user.value, password: form.password.value }).then(function (r) {
        if (r.status === 429) throw new Error("Too many tries. Wait a quarter of an hour.");
        if (!r.ok) throw new Error("That user and password are not the admin's.");
        form.password.value = "";
        show(true);
      }).catch(function (problem) {
        tell(problem.message, true);
      }).then(function () {
        enter.disabled = false;
      });
    });

    document.getElementById("sign-out").addEventListener("click", function () {
      fetch(shared.api + "admin/session", { method: "DELETE" }).then(function () {
        if (access) location.href = "/cdn-cgi/access/logout";
        else show(false);
      });
    });
  }

  var which = document.body.getAttribute("data-page");
  if (which === "shelf") shelf();
  else if (which === "preset") shared.one({
    kind: "presets",
    one: "preset",
    title: " — Flyback Presets",
    eyebrow: "Preset",
    shelf: "presets.html",
    submit: "submit.html",
    called: function (preset) { return preset.name; },
    reading: "Received. Flyback is reading it, and it joins the shelf in a few minutes. This page shows it as soon as it does.",
    draw: one,
    tools: { rename: true },
  });
  else if (which === "submit") shared.submit({
    kind: "presets",
    one: "preset",
    file: "file",
    picked: picked,
    sent: function (answer) {
      location.href = "preset.html?id=" + answer.id;
      return true;
    },
  });
  else if (which === "admin") signIn();
})();
