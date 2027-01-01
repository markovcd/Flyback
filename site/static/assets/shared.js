// What the pages of shared presets, plugins and packs have in common: asking the API, drawing an element,
// a shelf with its search and pages, one thing's page, the form that submits one, and the admin's buttons and lists.
window.FlybackShared = (function () {
  var api = "api/v1/";

  function make(tag, attrs, text) {
    var node = document.createElement(tag);
    for (var key in attrs || {}) node.setAttribute(key, attrs[key]);
    if (text != null) node.textContent = text;
    return node;
  }

  function size(bytes) {
    return bytes < 1024 ? bytes + " B"
      : bytes < 1048576 ? Math.round(bytes / 1024) + " KB"
      : (bytes / 1048576).toFixed(1) + " MB";
  }

  function day(when) {
    return new Date(when).toLocaleDateString(undefined, { year: "numeric", month: "short", day: "numeric" });
  }

  /** The words said for a key, in a list of pairs of the two; the key where it is not listed. */
  function worded(pairs, key) {
    var found = pairs.filter(function (pair) { return pair[0] === key; })[0];
    return found ? found[1] : key;
  }

  /** Tags, each linking to the shelf of what carries it. */
  function tagged(tags, shelf, into) {
    var row = make("div", { class: "chips" });
    tags.forEach(function (tag) {
      row.appendChild(make("a", { class: "chip", href: shelf + "?tag=" + encodeURIComponent(tag) }, tag));
    });
    into.appendChild(row);
  }

  /** When it was sent, its size and its downloads, on its own page. */
  function numbers(item, into) {
    into.appendChild(make("span", null, day(item.submitted)));
    into.appendChild(make("span", null, size(item.size)));
    into.appendChild(make("span", null, item.downloads + (item.downloads === 1 ? " download" : " downloads")));
  }

  /** What writes in a status line, in red where it is bad news. */
  function teller(status) {
    return function (text, bad) {
      status.textContent = text;
      status.classList.toggle("bad", !!bad);
    };
  }

  // ---- the API --------------------------------------------------------------

  /** What the API answers an address with; fails where it answers with an error. */
  function read(address) {
    return fetch(api + address).then(function (r) {
      if (!r.ok) throw new Error();
      return r.json();
    });
  }

  /** Sends an object as JSON, and passes on the whole response. */
  function send(address, method, body) {
    return fetch(api + address, { method: method, headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
  }

  /** Whether there is an admin, and whether this is them; neither where no API answers. */
  function admin() {
    return read("admin").catch(function () { return { enabled: false, signedIn: false }; });
  }

  // ---- the admin ------------------------------------------------------------

  /**
   * The admin's buttons for one preset, plugin or pack: publish or unpublish, and delete. done hears "changed" or "deleted".
   * more.rename adds Rename, and more.file a Download of that address.
   */
  function tools(kind, item, name, done, more) {
    var row = make("div", { class: "admin-tools" });
    var address = "admin/" + kind + "/" + item.id;

    /** ask gives the request to make, or null where the admin thought better of it. */
    function button(label, ask, heard, danger) {
      var node = make("button", { type: "button", class: "button small" + (danger ? " danger" : "") }, label);
      node.addEventListener("click", function () {
        var asked = ask();
        if (!asked) return;
        node.disabled = true;
        asked.then(function (r) {
          if (r.status === 401) throw new Error("You are signed out.");
          if (!r.ok) throw new Error("That did not work.");
          done(heard);
        }).catch(function (problem) { alert(problem.message); node.disabled = false; });
      });
      row.appendChild(node);
    }

    if (more && more.rename) button("Rename", function () {
      var given = prompt("Rename the preset", name);
      return given && given.trim() && given !== name ? send(address, "PATCH", { name: given }) : null;
    }, "changed");

    button(item.published ? "Unpublish" : "Publish", function () {
      return send(address, "PATCH", { published: !item.published });
    }, "changed");

    if (more && more.file) row.appendChild(make("a", { class: "button small", href: more.file }, "Download"));

    button("Delete", function () {
      return confirm("Delete “" + name + "” for good?") ? fetch(api + address, { method: "DELETE" }) : null;
    }, "deleted", true);

    return row;
  }

  /** The admin's list of what people wrote (reports, letters), newest first, each with a Dismiss. draw fills one's header and body. */
  function inbox(kind, into, draw) {
    read("admin/" + kind).then(function (all) {
      into.replaceChildren(make("h2", null, all.length ? kind.charAt(0).toUpperCase() + kind.slice(1) : "No " + kind));

      all.forEach(function (item) {
        var card = make("article", { class: "card report-card" });
        var head = make("header");
        var body = make("div", { class: "body" });
        draw(item, head, body);

        var foot = make("div", { class: "foot" });
        foot.appendChild(make("span", null, new Date(item.submitted).toLocaleString()));
        var dismiss = make("button", { type: "button", class: "button small" }, "Dismiss");
        dismiss.addEventListener("click", function () {
          dismiss.disabled = true;
          fetch(api + "admin/" + kind + "/" + item.id, { method: "DELETE" }).then(function (r) {
            if (!r.ok) throw new Error();
            inbox(kind, into, draw);
          }).catch(function () { dismiss.disabled = false; });
        });
        foot.appendChild(dismiss);
        body.appendChild(foot);

        card.appendChild(head);
        card.appendChild(body);
        into.appendChild(card);
      });
    }).catch(function () {
      into.replaceChildren(make("p", { class: "status bad" }, "The " + kind + " could not be read."));
    });
  }

  // ---- a shelf --------------------------------------------------------------

  /**
   * A page's shelf, with its search box, its pages and an address that opens it as it was left.
   *
   * page.kind is what the API calls the things on it, page.address the page's own, page.filters the names of what
   * else narrows it, and page.card draws one. page.changed hears of a new search, and page.found of what was found,
   * or null where nothing could be read; without it the shelf says so itself. Gives back state, what is searched
   * for, and load and restart, which read the shelf where it is or from its first page.
   */
  function shelf(page) {
    var params = new URLSearchParams(location.search);
    var narrowed = ["q"].concat(page.filters || []);
    var state = { page: Math.max(1, parseInt(params.get("page"), 10) || 1) };
    var search = document.getElementById("search");
    var grid = document.getElementById("shelf");
    var pager = document.getElementById("pager");
    var previous = document.getElementById("previous");
    var next = document.getElementById("next");
    var timer = 0;
    var asked = 0;

    narrowed.forEach(function (name) { state[name] = params.get(name) || ""; });
    search.value = state.q;

    function query() {
      var wanted = new URLSearchParams();
      narrowed.forEach(function (name) { if (state[name]) wanted.set(name, state[name]); });
      if (state.page > 1) wanted.set("page", state.page);
      var text = wanted.toString();
      return text ? "?" + text : "";
    }

    function show(found, pages) {
      grid.replaceChildren.apply(grid, found.items.map(page.card));

      pager.hidden = pages < 2;
      document.getElementById("where").textContent = "Page " + state.page + " of " + pages;
      previous.disabled = state.page <= 1;
      next.disabled = state.page >= pages;
    }

    function settled(found) {
      if (page.found) return page.found(found);

      document.getElementById("empty").hidden = !found || found.items.length > 0;
      if (found) return;
      pager.hidden = true;
      grid.replaceChildren(make("p", { class: "empty status bad" }, "The " + page.kind + " could not be read."));
    }

    /** Reads the shelf; an answer that comes after a later reading began is dropped, and a page past the last is the last. */
    function load() {
      var mine = ++asked;
      history.replaceState(null, "", query() || page.address);

      read(page.kind + query()).catch(function () { return null; }).then(function (found) {
        if (mine !== asked) return;

        var pages = found ? Math.max(1, Math.ceil(found.total / found.pageSize)) : 1;
        if (found && state.page > pages) {
          state.page = pages;
          return load();
        }

        if (found) show(found, pages);
        settled(found);
      });
    }

    function restart() {
      state.page = 1;
      load();
      if (page.changed) page.changed();
    }

    function turn(by) {
      state.page += by;
      load();
      scrollTo(0, 0);
    }

    search.addEventListener("input", function () {
      clearTimeout(timer);
      timer = setTimeout(function () { state.q = search.value.trim(); restart(); }, 250);
    });
    previous.addEventListener("click", function () { turn(-1); });
    next.addEventListener("click", function () { turn(1); });

    return { state: state, load: load, restart: restart };
  }

  // ---- one of them ----------------------------------------------------------

  /** A submission still being read, whose page shows it once it is, or one that was refused and why. */
  function waiting(page, into, item) {
    var text = make("div");
    text.appendChild(make("span", { class: "eyebrow" }, page.eyebrow));
    text.appendChild(make("h1", null, page.called(item)));

    if (item.status === "refused") {
      text.appendChild(make("p", { class: "lede" }, "It was not taken: " + item.reason));
      text.appendChild(make("a", { class: "button", href: page.submit }, "Submit another"));
    } else {
      text.appendChild(make("p", { class: "lede" }, page.reading));
      setTimeout(function () { location.reload(); }, 30000);
    }

    into.replaceChildren(text);
  }

  /**
   * The page of the one its address names.
   *
   * page.kind is what the API calls them and page.one a single one, page.title what follows its name in the title,
   * page.shelf and page.submit the pages it came from, page.called and page.reading what a submission is called and
   * what is said while it is read, and page.draw draws one into the page's element, given the admin's buttons for it
   * or the visitor's Report, whichever this is.
   */
  function one(page) {
    var id = new URLSearchParams(location.search).get("id");
    var into = document.getElementById(page.one);

    admin().then(function (state) {
      return read(page.kind + "/" + encodeURIComponent(id || "")).then(function (item) {
        var checked = item.status === "checked";
        document.title = (checked ? item.name : page.called(item)) + page.title;
        if (!checked) return waiting(page, into, item);

        page.draw(item, into, state.signedIn
          ? tools(page.kind, item, item.name, function (what) {
            if (what === "deleted") location.href = page.shelf;
            else location.reload();
          }, page.tools)
          : FlybackReports.form(page.one, item.id, item.name));
      });
    }).catch(function () {
      into.replaceChildren(make("p", { class: "empty" }, "There is no such " + page.one + "."));
    });
  }

  // ---- submitting -----------------------------------------------------------

  /**
   * The form that submits a file.
   *
   * page.kind is what the API calls them and page.one a single one, page.file what its file is called, page.picked hears
   * of the file chosen, or none, and page.sent of the API's answer: it says so, in the status line or in the page's
   * place for what was received, or answers true where it leaves the page.
   */
  function submit(page) {
    var form = document.getElementById("submit");
    var file = document.getElementById("file");
    var button = document.getElementById("send");
    var received = document.getElementById("received");
    var tell = teller(document.getElementById("status"));

    file.addEventListener("change", function () {
      tell("");
      page.picked(file.files[0], tell);
    });

    form.addEventListener("submit", function (e) {
      e.preventDefault();
      button.disabled = true;
      if (received) received.hidden = true;
      tell("Sending…");

      fetch(api + page.kind, { method: "POST", body: new FormData(form) }).then(function (r) {
        if (r.status === 429) throw new Error("That is a lot of submissions at once. Try again in an hour.");
        if (r.status === 413) throw new Error("That " + page.file + " is too large.");
        if (!r.ok) return r.json().catch(function () { return {}; }).then(function (answer) { throw new Error(answer.error || ""); });

        return r.json().then(function (answer) {
          if (page.sent(answer, tell, received)) return;
          form.reset();
          button.disabled = false;
        });
      }).catch(function (problem) {
        tell(problem.message || "The " + page.one + " was not taken.", true);
        button.disabled = false;
      });
    });
  }

  /** What complains of a file picked that does not end as it should, or is past the most bytes the site takes. */
  function only(ending, most, called, file) {
    return function (chosen, tell) {
      if (!chosen) return;
      if (chosen.name.slice(-ending.length).toLowerCase() !== ending) tell("That is not " + called + ". Send a " + ending + " file.", true);
      else if (chosen.size > most) tell("That " + file + " is too large.", true);
    };
  }

  return {
    api: api, make: make, size: size, day: day, worded: worded, tagged: tagged, numbers: numbers, teller: teller,
    read: read, send: send, admin: admin, tools: tools, inbox: inbox, shelf: shelf, one: one, submit: submit, only: only,
  };
})();
