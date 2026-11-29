// Drives the composer.attach / send members of src/Huddle.App/wwwroot/composer.js (exposed here as
// window.teamComposer) against a hand-made
// DOM, one scenario per argv[2], and prints a JSON object of what happened. ComposerAttachJsTests
// runs this with `node` and asserts on the output.
import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";

const root = process.argv[3];
const source = fs.readFileSync(path.join(root, "src", "Huddle.App", "wwwroot", "composer.js"), "utf8");

// composer.js is an ES module that exports only its public members. The tests also drive internals such as
// findToken, so the final export statement is cut off and the whole object is exposed as window.teamComposer
// inside the vm context only; production code exports nothing extra.
function asScript(moduleSource) {
    const exportStatement = /^export const \{[^}]*\} = composer;[ \t]*\r?\n?$/m;
    if (!exportStatement.test(moduleSource)) {
        throw new Error("composer.js no longer ends with `export const { ... } = composer;`.");
    }
    return moduleSource.replace(exportStatement, "") + "\nwindow.teamComposer = composer;";
}

const script = asScript(source);

class FakeNode {
    constructor() {
        this.handlers = {};
        this.classes = new Set();
        this.classList = {
            add: (c) => this.classes.add(c),
            remove: (c) => this.classes.delete(c),
            contains: (c) => this.classes.has(c),
        };
    }
    addEventListener(type, fn) { (this.handlers[type] ??= []).push(fn); }
    async fire(type, event) {
        for (const fn of this.handlers[type] ?? []) { await fn(event); }
        return event;
    }
    contains(other) { return other === this || (this.children ?? []).includes(other); }
}

function ev(extra = {}) {
    const e = { defaultPrevented: false, preventDefault() { e.defaultPrevented = true; }, ...extra };
    return e;
}

const box = new FakeNode();
const textarea = new FakeNode();
textarea.value = "hello";
textarea.closest = (selector) => (selector === ".composer-box" ? box : null);
textarea.focus = () => { };
box.children = [textarea];

const input = new FakeNode();
input.files = null;
input.changes = 0;
input.dispatchEvent = (e) => { if (e.type === "change") { input.changes++; } return true; };
const host = { querySelector: (s) => (s === "input[type=file]" ? input : null) };
const emptyHost = { querySelector: () => null };

class FakeDataTransfer {
    constructor() {
        this.files = [];
        this.items = { add: (f) => this.files.push(f) };
    }
}

const context = {
    DataTransfer: FakeDataTransfer,
    Event: class { constructor(type) { this.type = type; } },
    document: {},
};
context.window = context;
vm.createContext(context);
vm.runInContext(script, context);

const file = { name: "image.png" };
const calls = [];
const ref = { invokeMethodAsync: async (name, ...args) => { calls.push(name); return name === "SendAsync" ? ref.sendResult : undefined; } };
const out = {};
const scenario = process.argv[2];

function attach(h) { context.window.teamComposer.attach(textarea, ref, null, h); }

if (scenario === "paste-files") {
    attach(host);
    const e = await textarea.fire("paste", ev({ clipboardData: { files: [file] } }));
    out.prevented = e.defaultPrevented;
    out.assigned = input.files?.length;
    out.first = input.files?.[0]?.name;
    out.changes = input.changes;
} else if (scenario === "paste-text") {
    attach(host);
    const e = await textarea.fire("paste", ev({ clipboardData: { files: [] } }));
    out.prevented = e.defaultPrevented;
    out.assigned = input.files === null ? null : input.files.length;
    out.changes = input.changes;
} else if (scenario === "drag-drop") {
    attach(host);
    const over = await box.fire("dragover", ev({ dataTransfer: { types: ["Files"], files: [] } }));
    out.overPrevented = over.defaultPrevented;
    out.droppingDuring = box.classes.has("composer-dropping");
    await box.fire("dragleave", ev({ relatedTarget: null }));
    out.droppingAfterLeave = box.classes.has("composer-dropping");
    await box.fire("dragover", ev({ dataTransfer: { types: ["Files"], files: [] } }));
    const drop = await box.fire("drop", ev({ dataTransfer: { types: ["Files"], files: [file] } }));
    out.dropPrevented = drop.defaultPrevented;
    out.droppingAfterDrop = box.classes.has("composer-dropping");
    out.assigned = input.files?.length;
    out.changes = input.changes;
} else if (scenario === "drag-text") {
    attach(host);
    const over = await box.fire("dragover", ev({ dataTransfer: { types: ["text/plain"], files: [] } }));
    out.overPrevented = over.defaultPrevented;
    out.dropping = box.classes.has("composer-dropping");
    const drop = await box.fire("drop", ev({ dataTransfer: { types: ["text/plain"], files: [] } }));
    out.dropPrevented = drop.defaultPrevented;
    out.changes = input.changes;
} else if (scenario === "drag-inner-leave") {
    attach(host);
    await box.fire("dragover", ev({ dataTransfer: { types: ["Files"], files: [] } }));
    await box.fire("dragleave", ev({ relatedTarget: textarea }));
    out.dropping = box.classes.has("composer-dropping");
} else if (scenario === "no-host" || scenario === "no-input") {
    attach(scenario === "no-host" ? null : emptyHost);
    const files = { dataTransfer: { types: ["Files"], files: [file] } };
    const text = { dataTransfer: { types: ["text/plain"], files: [] } };
    out.overPrevented = (await box.fire("dragover", ev(files))).defaultPrevented;
    out.dropPrevented = (await box.fire("drop", ev(files))).defaultPrevented;
    out.dropping = box.classes.has("composer-dropping");
    out.textOverPrevented = (await box.fire("dragover", ev(text))).defaultPrevented;
    out.textDropPrevented = (await box.fire("drop", ev(text))).defaultPrevented;
    out.pastePrevented = (await textarea.fire("paste", ev({ clipboardData: { files: [file] } }))).defaultPrevented;
    out.keydown = (textarea.handlers.keydown ?? []).length;
} else if (scenario === "paste-input-replaced" || scenario === "drop-input-replaced") {
    let current = input;
    attach({ querySelector: (s) => (s === "input[type=file]" ? current : null) });
    const replacement = new FakeNode();
    replacement.files = null;
    replacement.changes = 0;
    replacement.dispatchEvent = (e) => { if (e.type === "change") { replacement.changes++; } return true; };
    current = replacement;
    if (scenario === "paste-input-replaced") {
        await textarea.fire("paste", ev({ clipboardData: { files: [file] } }));
    } else {
        await box.fire("drop", ev({ dataTransfer: { types: ["Files"], files: [file] } }));
    }
    out.oldChanges = input.changes;
    out.newChanges = replacement.changes;
    out.newAssigned = replacement.files?.length;
} else if (scenario === "send-held" || scenario === "send-posted") {
    attach(null);
    ref.sendResult = scenario === "send-posted";
    await context.window.teamComposer.send(textarea);
    out.value = textarea.value;
} else if (scenario === "resize-observer" || scenario === "resize-same-width") {
    // A ResizeObserver stand-in: it records what it observes and lets the scenario deliver a size change.
    const observers = [];
    context.ResizeObserver = class {
        constructor(callback) { this.callback = callback; this.targets = []; this.disconnected = false; observers.push(this); }
        observe(target) { this.targets.push(target); }
        disconnect() { this.disconnected = true; }
    };
    textarea.style = {};
    textarea.offsetHeight = 40;
    textarea.clientHeight = 38;
    textarea.scrollHeight = 100;
    attach(null);
    const observer = observers[0];
    out.count = observers.length;
    out.observesBox = observer?.targets[0] === box;
    observer.callback([{ contentRect: { width: 500 } }]);
    textarea.style.height = "999px";
    observer.callback([{ contentRect: { width: scenario === "resize-observer" ? 900 : 500 } }]);
    out.heightAfterResize = textarea.style.height;
    context.window.teamComposer.detach(textarea);
    out.disconnected = observer.disconnected;
    context.window.teamComposer.detach(textarea);
} else if (scenario === "pick-typed-during" || scenario === "pick-double-tab") {
    // A textarea with a caret, and a PickAsync that answers only when the scenario lets it: the Human keeps typing
    // (and may press Tab again) while the pick is in flight, as on a slow Blazor Server link.
    textarea.value = "";
    textarea.selectionStart = 0;
    textarea.setSelectionRange = (s) => { textarea.selectionStart = s; };
    textarea.setRangeText = (replacement, start, end) => {
        textarea.value = textarea.value.slice(0, start) + replacement + textarea.value.slice(end);
        textarea.selectionStart = start + replacement.length;
    };
    textarea.dispatchEvent = (e) => { void textarea.fire(e.type, ev()); return true; };
    context.document.execCommand = () => false;
    const type = (s) => {
        textarea.value = textarea.value.slice(0, textarea.selectionStart) + s + textarea.value.slice(textarea.selectionStart);
        textarea.selectionStart += s.length;
    };
    let releasePick;
    let picks = 0;
    const pickRef = {
        invokeMethodAsync: (name) => {
            if (name !== "PickAsync") { return Promise.resolve(undefined); }
            picks++;
            return new Promise((resolve) => { releasePick = () => resolve("@Marketing Expert"); });
        },
    };
    context.window.teamComposer.attach(textarea, pickRef, null, null);
    type("@mkt");
    await textarea.fire("input", ev());
    const tab = () => textarea.fire("keydown", ev({ key: "Tab", shiftKey: false }));
    const firstTab = tab();
    type(" hello there");
    if (scenario === "pick-double-tab") {
        await tab();
    }
    releasePick();
    await firstTab;
    out.value = textarea.value;
    out.caret = textarea.selectionStart;
    out.picks = picks;
} else if (scenario === "send-legacy") {
    attach(null);
    ref.sendResult = undefined;
    await context.window.teamComposer.send(textarea);
    out.value = textarea.value;
}

console.log(JSON.stringify(out));
