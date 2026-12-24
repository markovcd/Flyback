// Reporting a preset, plugin or pack to the admin, and the admin's list of reports.
window.FlybackReports = (function () {
  var make = FlybackShared.make;

  var reasons = [
    ["broken", "It does not open or does not work"],
    ["harmful", "It is harmful, or does something it does not say"],
    ["offensive", "It is offensive"],
    ["stolen", "It is somebody else's work"],
    ["other", "Something else"],
  ];

  /** A Report button that opens the form beneath it, for the preset or plugin called name. */
  function form(kind, id, name) {
    var box = make("div", { class: "report" });
    var open = make("button", { type: "button", class: "button small quiet-button" }, "Report");
    var sheet = make("form", { class: "report-form", hidden: "" });

    sheet.appendChild(make("p", { class: "quiet" },
      "Tell the admin what is wrong with “" + name + "”. It stays listed until they have looked."));

    var list = make("fieldset");
    list.appendChild(make("legend", null, "What is wrong"));
    reasons.forEach(function (reason, i) {
      var label = make("label");
      var radio = make("input", { type: "radio", name: "reason", value: reason[0] });
      if (i === 0) radio.required = true;
      label.appendChild(radio);
      label.appendChild(document.createTextNode(reason[1]));
      list.appendChild(label);
    });
    sheet.appendChild(list);

    var details = make("textarea", { name: "details", rows: "3", maxlength: "1000", placeholder: "What happened (optional)" });
    sheet.appendChild(details);

    var row = make("div", { class: "actions" });
    var send = make("button", { type: "submit", class: "button small primary" }, "Send report");
    var cancel = make("button", { type: "button", class: "button small" }, "Cancel");
    row.appendChild(send);
    row.appendChild(cancel);
    sheet.appendChild(row);

    var status = make("p", { class: "status", role: "status" });
    var tell = FlybackShared.teller(status);
    sheet.appendChild(status);

    open.addEventListener("click", function () {
      sheet.hidden = false;
      open.hidden = true;
    });
    cancel.addEventListener("click", function () {
      sheet.hidden = true;
      open.hidden = false;
      tell("");
    });

    sheet.addEventListener("submit", function (e) {
      e.preventDefault();
      send.disabled = true;
      tell("Sending…");

      FlybackShared.send(kind + "s/" + encodeURIComponent(id) + "/reports", "POST", {
        reason: sheet.reason.value,
        details: details.value,
      }).then(function (r) {
        if (r.status === 429) throw new Error("That is a lot of reports at once. Try again in an hour.");
        if (!r.ok) throw new Error("The report was not taken.");
        box.replaceChildren(make("p", { class: "status" }, "Reported. Thank you: the admin will look at it."));
      }).catch(function (problem) {
        tell(problem.message, true);
        send.disabled = false;
      });
    });

    box.appendChild(open);
    box.appendChild(sheet);
    return box;
  }

  /** The admin's list of every report, newest first, each with a Dismiss. */
  function list(into) {
    FlybackShared.inbox("reports", into, function (report, head, body) {
      var page = report.kind === "plugin" ? "plugin.html?id=" : report.kind === "pack" ? "#pack-" : "preset.html?id=";

      head.appendChild(make("span", { class: "eyebrow" }, report.kind));
      if (report.name) head.appendChild(make("a", { href: page + encodeURIComponent(report.subject) }, report.name));
      else head.appendChild(make("span", { class: "quiet" }, "Deleted"));

      body.appendChild(make("p", null, FlybackShared.worded(reasons, report.reason)));
      if (report.details) body.appendChild(make("p", { class: "details" }, report.details));
    });
  }

  return { form: form, list: list };
})();
