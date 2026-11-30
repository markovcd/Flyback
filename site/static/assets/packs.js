// The shelf of shared module packs, submitting one, and the admin's list of checked packs: every version, each published, unpublished or deleted from there.
window.FlybackPacks = (function () {
  var api = "api/v1/";

  function make(tag, attrs, text) {
    var node = document.createElement(tag);
    for (var key in attrs || {}) node.setAttribute(key, attrs[key]);
    if (text != null) node.textContent = text;
    return node;
  }

  function size(bytes) {
    return bytes < 1024 ? bytes + " B" : Math.round(bytes / 1024) + " KB";
  }

  /** Every pack the admin can see, newest first, a page at a time. */
  function all(at, into) {
    return fetch(api + "packs?page=" + at).then(function (r) {
      if (!r.ok) throw new Error();
      return r.json();
    }).then(function (page) {
      var got = into.concat(page.items);
      return page.items.length > 0 && got.length < page.total ? all(at + 1, got) : got;
    });
  }

  /** Publish or unpublish, and delete; again is called once the change is made. */
  function tools(pack, again) {
    var row = make("div", { class: "admin-tools" });

    function button(label, init, danger) {
      var node = make("button", { type: "button", class: "button small" + (danger ? " danger" : "") }, label);
      node.addEventListener("click", function () {
        if (danger && !confirm("Delete “" + pack.pack + " " + pack.version + "” for good?")) return;
        node.disabled = true;
        fetch(api + "admin/packs/" + pack.id, init).then(function (r) {
          if (r.status === 401) throw new Error("You are signed out.");
          if (!r.ok) throw new Error("That did not work.");
          again();
        }).catch(function (problem) { alert(problem.message); node.disabled = false; });
      });
      row.appendChild(node);
    }

    button(pack.published ? "Unpublish" : "Publish", {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ published: !pack.published }),
    });
    row.appendChild(make("a", { class: "button small", href: api + "admin/packs/" + pack.id + "/file" }, "Download"));
    button("Delete", { method: "DELETE" }, true);
    return row;
  }

  function card(pack, again) {
    var article = make("article", { class: "card report-card pack-card" + (pack.published ? "" : " unpublished") });
    article.id = "pack-" + pack.id;
    var head = make("header");
    head.appendChild(make("span", { class: "eyebrow" }, pack.published ? "Published" : "Unpublished"));
    head.appendChild(make("span", null, pack.pack + " " + pack.version));
    article.appendChild(head);

    var body = make("div", { class: "body" });
    body.appendChild(make("p", null, pack.modules.map(function (m) { return m.name; }).join(", ")));

    var foot = make("div", { class: "foot" });
    foot.appendChild(make("span", null, new Date(pack.submitted).toLocaleString() + " · " + size(pack.size) +
      (pack.downloads ? " · " + pack.downloads + " downloads" : "")));
    foot.appendChild(tools(pack, again));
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
    fetch(api + "packs/" + id).then(function (r) {
      if (!r.ok) throw new Error();
      return r.json();
    }).then(function (pack) {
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
      body.appendChild(make("p", null, pack.modules.map(function (m) { return m.name; }).join(", ")));
      card.appendChild(body);
      received.replaceChildren(card);
      received.hidden = false;
    }).catch(function () {
      setTimeout(function () { follow(id, received, tell); }, 30000);
    });
  }

  function submit() {
    var form = document.getElementById("submit");
    var file = document.getElementById("file");
    var status = document.getElementById("status");
    var received = document.getElementById("received");
    var send = document.getElementById("send");

    function tell(text, bad) {
      status.textContent = text;
      status.classList.toggle("bad", !!bad);
    }

    file.addEventListener("change", function () {
      tell("");
      var chosen = file.files[0];
      if (chosen && !/\.fbks$/i.test(chosen.name)) tell("That is not a module pack. Send a .fbks file.", true);
      else if (chosen && chosen.size > 1048576) tell("That pack is too large.", true);
    });

    form.addEventListener("submit", function (e) {
      e.preventDefault();
      send.disabled = true;
      received.hidden = true;
      tell("Sending…");

      fetch(api + "packs", { method: "POST", body: new FormData(form) }).then(function (r) {
        if (r.status === 429) throw new Error("That is a lot of submissions at once. Try again in an hour.");
        if (r.status === 413) throw new Error("That pack is too large.");
        return r.json().then(function (answer) {
          if (!r.ok) throw new Error(answer.error || "The pack was not taken.");

          tell("Received. Flyback is reading it now; this page says what it found in a minute or two.");
          form.reset();
          send.disabled = false;
          follow(answer.id, received, tell);
        });
      }).catch(function (problem) {
        tell(problem.message || "The pack was not taken.", true);
        send.disabled = false;
      });
    });
  }

  // ---- the shelf ----------------------------------------------------------

  function shelf() {
    var params = new URLSearchParams(location.search);
    var state = { q: params.get("q") || "", page: +params.get("page") || 1 };
    var search = document.getElementById("search");
    var grid = document.getElementById("shelf");
    var pager = document.getElementById("pager");
    var timer = 0;

    search.value = state.q;

    function remember() {
      var query = new URLSearchParams();
      if (state.q) query.set("q", state.q);
      if (state.page > 1) query.set("page", state.page);
      var text = query.toString();
      history.replaceState(null, "", text ? "?" + text : "shared-packs.html");
    }

    function shelfCard(pack) {
      var article = make("article", { class: "card plugin" + (pack.published ? "" : " unpublished") });
      var header = make("header", null, pack.pack);
      if (!pack.published) header.appendChild(make("span", { class: "badge" }, "Unpublished"));
      article.appendChild(header);

      var body = make("div", { class: "body" });
      var facts = make("div", { class: "facts" });
      facts.appendChild(make("span", null, "Version " + pack.version));
      if (pack.versions > 1) facts.appendChild(make("span", null, pack.versions + " versions"));
      facts.appendChild(make("span", null, size(pack.size)));
      body.appendChild(facts);
      body.appendChild(FlybackRatings.stars(pack.rating));
      body.appendChild(make("p", { class: "modules" }, pack.modules.map(function (m) { return m.name; }).join(", ")));

      var foot = make("div", { class: "foot" });
      foot.appendChild(make("span", null, new Date(pack.submitted).toLocaleDateString(undefined, { year: "numeric", month: "short", day: "numeric" })));
      foot.appendChild(make("a", { class: "button small", href: pack.file, download: pack.fileName }, "Download"));
      body.appendChild(foot);
      body.appendChild(FlybackReports.form("pack", pack.id, pack.pack));

      article.appendChild(body);
      return article;
    }

    function load() {
      remember();
      var query = new URLSearchParams({ page: state.page });
      if (state.q) query.set("q", state.q);

      fetch(api + "packs?" + query).then(function (r) { return r.json(); }).then(function (found) {
        grid.replaceChildren.apply(grid, found.items.map(shelfCard));
        document.getElementById("empty").hidden = found.items.length > 0;

        var pages = Math.max(1, Math.ceil(found.total / found.pageSize));
        pager.hidden = pages < 2;
        document.getElementById("where").textContent = "Page " + state.page + " of " + pages;
        document.getElementById("previous").disabled = state.page <= 1;
        document.getElementById("next").disabled = state.page >= pages;
      });
    }

    search.addEventListener("input", function () {
      clearTimeout(timer);
      timer = setTimeout(function () { state.q = search.value.trim(); state.page = 1; load(); }, 250);
    });
    document.getElementById("previous").addEventListener("click", function () { state.page--; load(); scrollTo(0, 0); });
    document.getElementById("next").addEventListener("click", function () { state.page++; load(); scrollTo(0, 0); });

    load();
  }

  var which = document.body && document.body.getAttribute("data-page");
  if (which === "submit-pack") submit();
  else if (which === "packs") shelf();

  return { list: list };
})();
