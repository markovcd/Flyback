// The admin's list of letters people wrote from inside Flyback.
window.FlybackLetters = (function () {
  var make = FlybackShared.make;

  var moods = [
    ["good", "Something works well"],
    ["bad", "Something is wrong"],
    ["idea", "Something I would like"],
    ["other", "Something else"],
  ];

  /** Every letter, newest first, each with a Dismiss. */
  function list(into) {
    FlybackShared.inbox("letters", into, function (letter, head, body) {
      head.appendChild(make("span", { class: "eyebrow" }, FlybackShared.worded(moods, letter.mood)));
      if (letter.contact) head.appendChild(make("span", null, letter.contact));
      else head.appendChild(make("span", { class: "quiet" }, "No address"));

      body.appendChild(make("p", null, letter.message));

      var about = [letter.version && "Version " + letter.version, letter.platform, letter.plugins]
        .filter(Boolean).join(" · ");
      if (about) body.appendChild(make("p", { class: "details" }, about));
    });
  }

  return { list: list };
})();
