// Run with Node.js 20+ from the repository root.
const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const app = fs.readFileSync(path.join(__dirname, "../app.js"), "utf8");
const html = fs.readFileSync(path.join(__dirname, "../index.html"), "utf8");
const key = "kuittiflow.receipts.v1";
const pages = "https://saeedbabai92.github.io";
const local = "http://127.0.0.1:5173";
const image = new File(["sample"], "receipt.png", { type: "image/png" });
const euros = element => element.textContent.replace(/\s/g, "");
process.env.TZ = "Europe/Helsinki";

class Clock extends Date {
    constructor(...args) {
        // Sunday in UTC, Monday and the first day of a new month in Helsinki.
        super(...(args.length ? args : ["2026-05-31T21:15:00Z"]));
    }
}

// Exercise the real event handlers with a minimal in-memory DOM and isolated storage.
function start({ receipts = [], origin = pages, fetch = assert.fail } = {}) {
    function element() {
        const events = {};
        return {
            children: [], value: "", hidden: true, checked: true, dataset: {},
            append(...items) { this.children.push(...items); },
            replaceChildren() { this.children = []; },
            classList: { toggle() {} },
            setAttribute() {}, removeAttribute() {}, reset() {}, focus() {},
            addEventListener(name, fn) { events[name] = fn; },
            trigger(name = "click") { return events[name]?.({ preventDefault() {} }); }
        };
    }
    const ids = [...html.matchAll(/\bid="([^"]+)"/g)].map(match => match[1]);
    const dom = Object.fromEntries(ids.map(id => [id, element()]));
    const buttons = ["week", "month"].map(mode => ({ ...element(), dataset: { mode } }));
    const store = new Map([[key, JSON.stringify(receipts)]]);
    vm.runInNewContext(app, {
        document: {
            getElementById: id => dom[id],
            querySelectorAll: selector => selector === "#compareMode button" ? buttons : [],
            createElement: element
        },
        window: { scrollTo() {}, confirm: () => false },
        location: { origin }, localStorage: {
            getItem: name => store.get(name) ?? null,
            setItem: (name, value) => store.set(name, value)
        },
        Date: Clock, fetch, URL, FormData, AbortController, setTimeout, clearTimeout
    });
    function scan() {
        dom.receiptPhotoInput.files = [image];
        return dom.receiptPhotoInput.trigger("change");
    }
    return { dom, scan, buttons, read: () => JSON.parse(store.get(key)) };
}

test("all eleven receipts contribute to both totals, only the list is truncated", () => {
    const receipts = Array.from({ length: 11 }, (_, i) => ({
        merchant: "Kauppa " + i, amount: 0.1, createdAt: "2026-05-31T21:10:00Z"
    }));
    const { dom, buttons } = start({ receipts });
    assert.equal(dom.receiptList.children.length, 10);
    assert.equal(dom.kpiWeekHint.textContent, "11 kuittia");
    assert.equal(euros(dom.kpiWeek), "1,10€");
    assert.equal(euros(dom.kpiMonth), "1,10€");
    assert.equal(euros(dom.rightValue), "1,10€");
    buttons[1].trigger();
    assert.equal(euros(dom.rightValue), "1,10€");
    dom.showAllBtn.trigger();
    assert.equal(dom.receiptList.children.length, 11);
});

test("manual entry on Pages uses the local date, rejects invalid totals and keeps the entry timestamp", async () => {
    let calls = 0;
    const { dom, scan, read } = start({ fetch: () => calls++ });
    assert.equal(dom.scanOptions.hidden, true);
    await scan();
    assert.equal(calls, 0);
    dom.addBtn.trigger();
    assert.equal(dom.receiptDate.value, "2026-06-01");
    dom.merchant.value = " Testikauppa ";
    dom.receiptDate.value = "2026-05-31";
    for (const bad of ["", "0", "-1", "1.005", "1e2", "xyz"]) {
        dom.amount.value = bad;
        dom.receiptForm.trigger("submit");
        assert.equal(read().length, 0);
    }
    dom.amount.value = "13,50";
    dom.receiptForm.trigger("submit");
    const [item] = read();
    assert.equal(item.receiptDate, "2026-05-31");
    assert.equal(item.createdAt, "2026-05-31T21:15:00.000Z");
    assert.equal(item.amount, 13.5);
    assert.equal(item.merchant, "Testikauppa");
    assert.equal(euros(dom.kpiWeek), "0,00€");
    assert.equal(euros(dom.kpiMonth), "0,00€");
    assert.equal(euros(dom.leftValue), "13,50€");
    assert.equal(calls, 0);
});

test("example receipts can be removed separately without changing legacy receipts", () => {
    const old = { merchant: "Kauppa", amount: 7, reviewed: true, createdAt: "2026-06-01T00:00:00.000Z" };
    const { dom, read } = start({ receipts: [old] });
    dom.seedBtn.trigger();
    assert.equal(read().length, 6);
    dom.resetBtn.trigger(); // Decline confirmation.
    assert.equal(read().length, 6);
    dom.seedBtn.trigger();
    assert.deepEqual(read(), [old]);
    assert.equal(euros(dom.kpiMonth), "7,00€");
});

test("local OCR needs a chosen image and explicit confirmation even with confident results", async () => {
    const calls = [];
    const { dom, scan, read } = start({ origin: local, fetch: async (url, options) => {
        calls.push([url, options]);
        return { ok: true, json: async () => ({
            storeName: "Kauppa", receiptDate: "2026-05-28", totalAmount: 12.5, signals: { needsReview: false }
        }) };
    } });
    assert.equal(dom.scanOptions.hidden, false);
    assert.equal(calls.length, 0);
    await scan();
    assert.equal(calls[0][0], "http://localhost:5254/api/receipts");
    assert.equal(calls[0][1].body.get("image").name, "receipt.png");
    assert.equal(calls[0][1].redirect, "error");
    assert.equal(dom.amount.value, "12,50");
    assert.equal(dom.receiptDate.value, "2026-05-28");
    assert.deepEqual(read(), []);
    dom.amount.value = "10.75";
    dom.receiptForm.trigger("submit");
    assert.equal(read()[0].amount, 10.75);
    assert.equal(dom.photoPreviewImg.hidden, true);
    assert.equal(read()[0].photoDataUrl, undefined);
});

test("missing OCR data and failed recognition allow manual entry without invented values", async () => {
    for (const response of [
        { ok: true, json: async () => ({ storeName: null, receiptDate: null, totalAmount: null, signals: { needsReview: true } }) },
        { ok: false }
    ]) {
        const { dom, scan, read } = start({ origin: local, fetch: async () => response });
        await scan();
        assert.equal(dom.receiptFields.disabled, false);
        assert.equal(dom.merchant.value, "");
        assert.equal(dom.receiptDate.value, "");
        assert.equal(dom.amount.value, "");
        assert.match(dom.reviewNote.textContent, /epävarma|epäonnistui/);
        assert.deepEqual(read(), []);
        dom.cancelBtn.trigger();
    }
});
