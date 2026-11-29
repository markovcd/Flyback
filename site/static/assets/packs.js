// The admin's list of checked module packs: every version, each published, unpublished or deleted from here.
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

  return { list: list };
})();
