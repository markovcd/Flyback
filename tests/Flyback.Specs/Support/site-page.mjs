// Opens one page of the built preset site on a stand-in document, under Node: runs every script the page loads,
// does what a visitor does there, and prints what came of it as JSON.
//
//   node site-page.mjs <site folder> <page.html> <visit.json>
//
// <visit.json> is { search, answers, acts }:
//   answers  each address the page asks, with or without its query and after its method where that is not GET
//            ("PATCH api/v1/admin/packs/p1"), to the JSON it is answered with. { "$status": 429, "$body": ... } answers
//            with that status, and { "$then": [...] } with each in turn, the last from then on. { "$late": ... }
//            comes only once the visitor has done everything. Any other address answers 404.
//   acts     in order: { "press": "Older" } a button by its words, { "type": "search", "value": "drift" } into an element,
//            { "pick": { "name": "a.fbks", "size": 9, "text": "..." } } a file.
//
// Prints { body, asked, alerts, waits, address, reloaded, title }: the page as it ended up, each element as
// { tag, attributes, text, hidden, disabled, children }; every request, as { method, address, body }; every alert; and
// every wait of a second or more, in milliseconds, none of which ends here.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import vm from 'node:vm';

const [folder, page, visitFile] = process.argv.slice(2);
const { search, answers, acts } = JSON.parse(readFileSync(visitFile, 'utf8'));
const html = readFileSync(join(folder, page), 'utf8');

class Element {
  constructor(tag) {
    this.tagName = tag;
    this.attributes = {};
    this.children = [];
    this.parent = null;
    this.own = '';
    this.hidden = false;
    this.disabled = false;
    this.value = '';
    this.files = [];
    this.heard = {};
    this.classList = {
      toggle: (name, on) => {
        const names = new Set((this.attributes.class ?? '').split(' ').filter(Boolean));
        if (on ?? !names.has(name)) names.add(name);
        else names.delete(name);
        this.attributes.class = [...names].join(' ');
      },
    };
  }

  get textContent() { return this.own + this.children.map(c => c.textContent).join(''); }

  set textContent(text) {
    this.own = String(text);
    this.children = [];
  }

  get firstChild() { return this.children[0] ?? null; }

  get parentNode() { return this.parent; }

  appendChild(child) {
    child.parent = this;
    this.children.push(child);
    return child;
  }

  replaceChildren(...children) {
    this.own = '';
    this.children = [];
    children.forEach(c => this.appendChild(c));
  }

  remove() { this.parent.children = this.parent.children.filter(c => c !== this); }

  setAttribute(name, value) {
    this.attributes[name] = String(value);
    if (name === 'hidden') this.hidden = true;
    if (name === 'value') this.value = String(value);
  }

  getAttribute(name) { return this.attributes[name] ?? null; }

  addEventListener(name, act) { (this.heard[name] ??= []).push(act); }

  hear(name) { (this.heard[name] ?? []).forEach(act => act({ preventDefault() {} })); }

  /** A form's: the files picked in it are let go. */
  reset() { this.all().forEach(e => e.files = []); }

  /** Itself and everything under it. */
  all() { return [this, ...this.children.flatMap(c => c.all())]; }

  matches(simple) {
    return simple.startsWith('.')
      ? (this.attributes.class ?? '').split(' ').includes(simple.slice(1))
      : this.tagName === simple;
  }

  /** Tags and `.name`s, one within another, which is all the pages ask. */
  querySelectorAll(selector) {
    return selector.split(' ').reduce(
      (within, simple) => [...new Set(within.flatMap(e => e.all().slice(1)).filter(e => e.matches(simple)))],
      [this]);
  }

  querySelector(selector) { return this.querySelectorAll(selector)[0] ?? null; }

  toJSON() {
    return {
      tag: this.tagName,
      attributes: this.attributes,
      text: this.own,
      hidden: this.hidden,
      disabled: this.disabled,
      children: this.children,
    };
  }
}

/** A form's field by its name; of radio buttons, the first, as though it were picked. */
for (const name of ['user', 'password', 'reason'])
  Object.defineProperty(Element.prototype, name, { get() { return this.all().find(e => e.attributes.name === name) ?? null; } });

/** The page's markup as elements. Hugo's output is well formed, but for the elements that never close. */
function parsed(markup) {
  const root = new Element('html');
  const never = new Set(['area', 'br', 'hr', 'img', 'input', 'link', 'meta', 'source']);
  let at = root;

  for (const [, text, close, open, attributes, closed] of markup.matchAll(
    /([^<]+)|<\/([a-z0-9]+)>|<([a-z0-9]+)((?:\s+[\w:-]+(?:=(?:"[^"]*"|[^\s>"]+))?)*)\s*(\/?)>/gi)) {
    if (text) {
      if (at.children.length === 0) at.own += text;
      else if (text.trim()) at.appendChild(Object.assign(new Element('#text'), { own: text }));
    } else if (close) {
      if (at.tagName !== close) throw new Error(`${page} closes ${close} where ${at.tagName} is open.`);
      at = at.parent;
    } else {
      const element = at.appendChild(new Element(open));
      for (const [, name, quoted, bare] of attributes.matchAll(/([\w:-]+)(?:=(?:"([^"]*)"|([^\s>"]+)))?/g))
        element.setAttribute(name, quoted ?? bare ?? '');
      if (!closed && !never.has(open)) at = element;
    }
  }

  return root;
}

const body = parsed(html.slice(html.indexOf('<body'), html.indexOf('</body>') + '</body>'.length)
  .replace(/<!--[\s\S]*?-->/g, '')
  .replace(/<(script|style)\b[^>]*>[\s\S]*?<\/\1>/g, '')).firstChild;

const document = {
  body,
  title: /<title>([^<]*)</.exec(html)[1],
  createElement: tag => new Element(tag),
  createTextNode: text => Object.assign(new Element('#text'), { own: text }),
  getElementById: id => body.all().find(e => e.attributes.id === id) ?? null,
  querySelectorAll: selector => body.querySelectorAll(selector),
};

const asked = [];
const alerts = [];
const waits = [];
const late = [];
let reloaded = false;

function answered(key) {
  const found = answers[key] ?? answers[key.split('?')[0]];
  if (!found?.$then) return found;

  return found.$then.length > 1 ? found.$then.shift() : found.$then[0];
}

function fetch(address, init) {
  const method = init?.method ?? 'GET';
  asked.push({ method, address, body: typeof init?.body === 'string' ? JSON.parse(init.body) : null });

  const found = answered(method === 'GET' ? address : `${method} ${address}`) ?? { $status: 404 };
  const answer = found.$late ?? found;
  const status = answer.$status ?? 200;
  const said = answer.$status ? answer.$body : answer;

  const response = {
    ok: status < 400,
    status,
    json: () => said === undefined ? Promise.reject(new SyntaxError('Unexpected token < in JSON')) : Promise.resolve(said),
  };

  return found.$late ? new Promise(resolve => late.push(() => resolve(response))) : Promise.resolve(response);
}

const location = { search, href: page + search, reload() { reloaded = true; } };

const window = {
  document,
  fetch,
  location,
  history: {
    replaceState(_state, _title, to) {
      location.search = to.startsWith('?') ? to : '';
      location.href = to.startsWith('?') ? page + to : to;
    },
  },
  URLSearchParams,
  Promise,
  FormData: class {},
  setTimeout(act, wait) {
    if (wait >= 1000) waits.push(wait);
    else setImmediate(act);
    return 0;
  },
  clearTimeout() {},
  scrollTo() {},
  alert(text) { alerts.push(text); },
  confirm: () => true,
  prompt: () => 'Renamed',
};
window.window = window;

const context = vm.createContext(window);

for (const [, script] of html.matchAll(/<script src="(assets\/[^"]+)"/g))
  vm.runInContext(readFileSync(join(folder, script), 'utf8'), context, { filename: script });

/** Every fetch answers at once, so a few turns of the loop settle every chain the page started. */
async function settle() {
  for (let turn = 0; turn < 20; turn++) await new Promise(resolve => setImmediate(resolve));
}

function named(id) {
  const found = document.getElementById(id);
  if (!found) throw new Error(`${page} has no #${id}.`);
  return found;
}

function shown(element) { return !element || (!element.hidden && shown(element.parent)); }

function press(words) {
  const button = body.querySelectorAll('button').find(e => shown(e) && e.textContent === words);

  if (!button) throw new Error(`${page} shows no button "${words}".`);
  if (button.disabled) throw new Error(`The button "${words}" on ${page} is off.`);
  button.hear('click');

  if (button.attributes.type !== 'submit') return;
  let form = button.parent;
  while (form.tagName !== 'form') form = form.parent;
  form.hear('submit');
}

await settle();

for (const act of acts) {
  if (act.press) press(act.press);
  if (act.type) {
    named(act.type).value = act.value;
    named(act.type).hear('input');
  }
  if (act.pick) {
    named('file').files = [{ ...act.pick, text: () => Promise.resolve(act.pick.text) }];
    named('file').hear('change');
  }
  await settle();
}

late.forEach(come => come());
await settle();

process.stdout.write(JSON.stringify({ body, asked, alerts, waits, address: location.href, reloaded, title: document.title }));
