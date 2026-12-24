// The shelf of shared module packs, submitting one, and the admin's list of checked packs: every version, each published, unpublished or deleted from there.
window.FlybackPacks = (function () {
  var shared = FlybackShared;
  var make = shared.make;

  /** The names of its modules. */
  function modules(pack) {
    return make("p", { class: "modules" }, pack.modules.map(function (m) { return m.name; }).join(", "));
  }

  /** Every pack the admin can see, newest first, a page at a time. */
  function all(at, into) {
    return shared.read("packs?page=" + at).then(function (page) {
      var got = into.concat(page.items);
      return page.items.length > 0 && got.length < page.total ? all(at + 1, got) : got;
    });
  }

  function card(pack, again) {
    var article = make("article", { class: "card report-card pack-card" + (pack.published ? "" : " unpublished") });
    article.id = "pack-" + pack.id;
    var head = make("header");
    head.appendChild(make("span", { class: "eyebrow" }, pack.published ? "Published" : "Unpublished"));
    head.appendChild(make("span", null, pack.pack + " " + pack.version));
    article.appendChild(head);

    var body = make("div", { class: "body" });
    body.appendChild(modules(pack));

    var foot = make("div", { class: "foot" });
    foot.appendChild(make("span", null, new Date(pack.submitted).toLocaleString() + " · " + shared.size(pack.size) +
      (pack.downloads ? " · " + pack.downloads + " downloads" : "")));
    foot.appendChild(shared.tools("packs", pack, pack.pack + " " + pack.version, again,
      { file: shared.api + "admin/packs/" + pack.id + "/file" }));
    body.appendChild(foot);

    article.appendChild(body);
    return article;
  }

  /** The admin's list of every pack version, into the given section. */
  function list(into) {
    function again() { list(into); }

    all(1, []).then(function (packs) {
      into.replaceChildren(make("h2", null, packs.length ? "Module packs" : "No module packs"));
      packs.forEach(function (pack) { into.appendChild(card(pack, again)); });
    }).catch(function () {
      into.replaceChildren(make("p", { class: "status bad" }, "The module packs could not be read."));
    });
  }

  // ---- submitting ---------------------------------------------------------

  /** What became of a sent pack: checked and waiting for review, refused and why, or still being read. */
  function follow(id, received, tell) {
    shared.read("packs/" + id).then(function (pack) {
      if (pack.status === "unchecked") {
        setTimeout(function () { follow(id, received, tell); }, 15000);
        return;
      }

      if (pack.status === "refused") {
        tell("It was not taken: " + pack.reason, true);
        return;
      }

      tell("Checked. " + pack.pack + " " + pack.version + " is offered in Flyback once it has been reviewed.");
      var card = make("article", { class: "card" });
      card.appendChild(make("header", null, pack.pack + " " + pack.version));
      var body = make("div", { class: "body" });
      body.appendChild(modules(pack));
      card.appendChild(body);
      received.replaceChildren(card);
      received.hidden = false;
    }).catch(function () {
      setTimeout(function () { follow(id, received, tell); }, 30000);
    });
  }

  // ---- the shelf ----------------------------------------------------------

  /** A pack as anyone sees it on the shelf. */
  function shelfCard(pack) {
    var article = make("article", { class: "card plugin" + (pack.published ? "" : " unpublished") });
    var header = make("header", null, pack.pack);
    if (!pack.published) header.appendChild(make("span", { class: "badge" }, "Unpublished"));
    article.appendChild(header);

    var body = make("div", { class: "body" });
    var facts = make("div", { class: "facts" });
    facts.appendChild(make("span", null, "Version " + pack.version));
    if (pack.versions > 1) facts.appendChild(make("span", null, pack.versions + " versions"));
    facts.appendChild(make("span", null, shared.size(pack.size)));
    body.appendChild(facts);
    body.appendChild(FlybackRatings.stars(pack.rating));
    body.appendChild(modules(pack));

    var foot = make("div", { class: "foot" });
    foot.appendChild(make("span", null, shared.day(pack.submitted)));
    foot.appendChild(make("a", { class: "button small", href: pack.file, download: pack.fileName }, "Download"));
    body.appendChild(foot);
    body.appendChild(FlybackReports.form("pack", pack.id, pack.pack));

    article.appendChild(body);
    return article;
  }

  var which = document.body.getAttribute("data-page");
  if (which === "packs") shared.shelf({ kind: "packs", address: "shared-packs.html", card: shelfCard }).load();
  else if (which === "submit-pack") shared.submit({
    kind: "packs",
    one: "pack",
    file: "pack",
    picked: shared.only(".fbks", 1048576, "a module pack", "pack"),
    sent: function (answer, tell, received) {
      tell("Received. Flyback is reading it now; this page says what it found in a minute or two.");
      follow(answer.id, received, tell);
    },
  });

  return { list: list };
})();
