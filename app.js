// KuittiFlow — paikallinen kuittikirjanpito
(function () {
    "use strict";

    const STORAGE_RECEIPTS = "kuittiflow.receipts.v1";
    const STORAGE_QUICKMODE = "kuittiflow.quickMode.v1";
    const localScan = [
        "http://localhost:3000", "http://127.0.0.1:3000",
        "http://localhost:5173", "http://127.0.0.1:5173"
    ].includes(location.origin);

    const el = id => document.getElementById(id);
    const form = el("receiptForm");
    const fields = el("receiptFields");
    const photo = el("receiptPhotoInput");
    const preview = el("photoPreviewImg");
    const quickMode = el("quickModeToggle");
    const sections = document.querySelectorAll(".section");
    const navButtons = document.querySelectorAll(".nav button");
    const compareButtons = document.querySelectorAll("#compareMode button");
    const currency = new Intl.NumberFormat("fi-FI", { style: "currency", currency: "EUR" });
    let mode = "week";
    let expanded = false;
    let pendingScan = null;

    // Ostos kuuluu kuittiin merkittyyn päivään riippumatta lisäysajasta tai aikavyöhykkeestä.
    function localDate(date) {
        const pad = number => String(number).padStart(2, "0");
        return date.getFullYear() + "-" + pad(date.getMonth() + 1) + "-" + pad(date.getDate());
    }

    function receiptDay(receipt) {
        if (receipt.receiptDate) return receipt.receiptDate;
        // Aiempi lomake tallensi valitun päivän UTC-keskiyönä createdAt-kenttään.
        if (receipt.reviewed) return receipt.createdAt.slice(0, 10);
        return localDate(new Date(receipt.createdAt));
    }

    function validDay(value) {
        if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
        const date = new Date(value + "T12:00:00");
        return Number.isFinite(date.getTime()) && localDate(date) === value;
    }

    function parseCents(value) {
        const match = /^(\d{1,9})(?:[,.](\d{1,2}))?$/.exec(value.trim());
        if (!match) return null;
        return Number(match[1]) * 100 + Number((match[2] || "").padEnd(2, "0"));
    }

    function showError(id, message) {
        el(id).textContent = message;
        el(id).hidden = !message;
    }

    function loadReceipts() {
        try {
            const raw = localStorage.getItem(STORAGE_RECEIPTS);
            const receipts = raw === null ? [] : JSON.parse(raw);
            if (!Array.isArray(receipts) || !receipts.every(r =>
                typeof r.merchant === "string" && Number.isFinite(r.amount) && validDay(receiptDay(r))
            )) throw new Error("Invalid receipt data");
            showError("storageError", "");
            return receipts;
        } catch {
            showError("storageError", "Kuitteja ei voitu lukea. Tarkista selaimen tallennusasetukset. Tietoja ei korvattu.");
            return null;
        }
    }

    function saveReceipts(receipts) {
        try {
            localStorage.setItem(STORAGE_RECEIPTS, JSON.stringify(receipts));
        } catch {
            showError("storageError", "Tallennus epäonnistui. Tarkista selaimen tallennustila ja käyttöoikeudet.");
            return false;
        }
        renderAll();
        return true;
    }

    function showSection(id) {
        if (id !== "receipt-review") {
            if (pendingScan) pendingScan.abort();
            pendingScan = null;
            if (!preview.hidden) {
                URL.revokeObjectURL(preview.src);
                preview.removeAttribute("src");
                preview.hidden = true;
            }
        }
        sections.forEach(section => section.classList.toggle("active", section.id === id));
        navButtons.forEach(button => button.classList.toggle("active", button.dataset.target === id));
        window.scrollTo(0, 0);
    }

    function setSummary(valueId, countId, period) {
        el(valueId).textContent = currency.format(period.cents / 100);
        el(countId).textContent = period.count === 1 ? "1 kuitti" : period.count + " kuittia";
    }

    function renderTotals(receipts, today) {
        const year = today.getFullYear();
        const month = today.getMonth();
        const monday = today.getDate() - (today.getDay() + 6) % 7;

        function summarize(start, end) {
            const from = localDate(start);
            const until = localDate(end);
            let cents = 0;
            let count = 0;
            for (const receipt of receipts) {
                const day = receiptDay(receipt);
                if (day >= from && day < until) {
                    cents += Math.round(receipt.amount * 100);
                    count++;
                }
            }
            return { cents, count };
        }

        const weekStart = new Date(year, month, monday);
        const monthStart = new Date(year, month, 1);
        const week = summarize(weekStart, new Date(year, month, monday + 7));
        const currentMonth = summarize(monthStart, new Date(year, month + 1, 1));
        setSummary("kpiWeek", "kpiWeekHint", week);
        setSummary("kpiMonth", "kpiMonthHint", currentMonth);

        const weekly = mode === "week";
        const previous = weekly
            ? summarize(new Date(year, month, monday - 7), weekStart)
            : summarize(new Date(year, month - 1, 1), monthStart);
        const current = weekly ? week : currentMonth;
        el("leftLabel").textContent = weekly ? "Viime viikko" : "Viime kuukausi";
        el("rightLabel").textContent = weekly ? "Tämä viikko" : "Tämä kuukausi";
        setSummary("leftValue", "leftHint", previous);
        setSummary("rightValue", "rightHint", current);
        el("diffValue").textContent = currency.format((current.cents - previous.cents) / 100);
    }

    function isExample(receipt) {
        return String(receipt.id).startsWith("seed_");
    }

    function renderAll() {
        const receipts = loadReceipts();
        if (!receipts) return;
        renderTotals(receipts, new Date());
        receipts.sort((a, b) => receiptDay(b).localeCompare(receiptDay(a)) ||
            new Date(b.createdAt) - new Date(a.createdAt));

        const hasExamples = receipts.some(isExample);
        el("demoNote").hidden = el("compareDemoNote").hidden = !hasExamples;
        el("seedBtn").textContent = hasExamples ? "Poista esimerkkikuitit" : "Lisää esimerkkikuitit";
        el("resetBtn").disabled = receipts.length === 0;
        el("emptyList").hidden = receipts.length > 0;
        el("showAllBtn").hidden = receipts.length <= 10;
        el("showAllBtn").textContent = expanded ? "Näytä 10 uusinta" : "Näytä kaikki";
        const visible = expanded ? receipts : receipts.slice(0, 10);
        el("listCount").textContent = receipts.length ? visible.length + " / " + receipts.length : "";

        const list = el("receiptList");
        list.replaceChildren();
        for (const receipt of visible) {
            const row = document.createElement("div");
            row.className = "row";
            const left = document.createElement("div");
            left.className = "left";
            const shop = document.createElement("div");
            shop.className = "shop";
            shop.textContent = receipt.merchant;
            const date = document.createElement("div");
            date.className = "date";
            date.textContent = new Date(receiptDay(receipt) + "T12:00:00").toLocaleDateString("fi-FI")
                + (isExample(receipt) ? " · Esimerkki" : "");
            const amount = document.createElement("div");
            amount.className = "amount";
            amount.textContent = currency.format(receipt.amount);
            left.append(shop, date);
            row.append(left, amount);
            list.append(row);
        }
    }

    function openReview(scanning) {
        form.reset();
        showError("formError", "");
        fields.disabled = scanning;
        el("receiptDate").value = scanning ? "" : localDate(new Date());
        el("reviewNote").textContent = scanning ? "Luetaan kuittia…" : "Täytä kaikki kentät ennen tallennusta.";
        showSection("receipt-review");
        if (!scanning) el("merchant").focus();
    }

    form.addEventListener("submit", event => {
        event.preventDefault();
        if (fields.disabled) return;
        const merchant = el("merchant").value.trim();
        const receiptDate = el("receiptDate").value;
        const cents = parseCents(el("amount").value);
        if (!merchant || merchant.length > 120) {
            return showError("formError", "Kirjoita kaupan nimi (1–120 merkkiä).");
        }
        if (!validDay(receiptDate)) return showError("formError", "Tarkista ostopäivä.");
        if (!cents) return showError("formError", "Kirjoita positiivinen summa enintään kahden desimaalin tarkkuudella, esimerkiksi 12,50.");

        const receipts = loadReceipts();
        if (!receipts) return;
        receipts.push({
            id: "r_" + Date.now(),
            createdAt: new Date().toISOString(),
            receiptDate,
            merchant,
            amount: cents / 100,
            reviewed: true
        });
        if (saveReceipts(receipts)) showSection(quickMode.checked ? "home" : "compare");
    });

    async function readPhoto(file) {
        if (!localScan || !file) return;
        openReview(true);
        const controller = new AbortController();
        pendingScan = controller;
        const timeout = setTimeout(() => controller.abort(), 30000);
        const note = el("reviewNote");
        try {
            if (!["image/jpeg", "image/png"].includes(file.type) || !file.size || file.size > 8 * 1024 * 1024) {
                note.textContent = "Valitse JPEG- tai PNG-kuva (enintään 8 MiB) tai täytä tiedot itse.";
                return;
            }
            preview.src = URL.createObjectURL(file);
            preview.hidden = false;
            const body = new FormData();
            body.append("image", file);
            const response = await fetch("http://localhost:5254/api/receipts", {
                method: "POST", body, signal: controller.signal, credentials: "omit", redirect: "error"
            });
            if (!response.ok) throw new Error("OCR failed");
            const result = await response.json();
            if (pendingScan !== controller) return;
            const store = typeof result.storeName === "string" ? result.storeName.trim() : "";
            const day = result.receiptDate;
            const cents = Number.isFinite(result.totalAmount) ? parseCents(String(result.totalAmount)) : null;
            el("merchant").value = store.length <= 120 ? store : "";
            el("receiptDate").value = validDay(day) ? day : "";
            el("amount").value = cents ? (cents / 100).toFixed(2).replace(".", ",") : "";
            note.textContent = result.signals?.needsReview !== false || !el("merchant").value || !el("receiptDate").value || !cents
                ? "Tunnistus on epävarma. Tarkista ja täydennä tiedot ennen tallennusta."
                : "Tarkista kuvasta poimitut tiedot ennen tallennusta.";
        } catch {
            if (pendingScan === controller) {
                note.textContent = "Kuvan tunnistus epäonnistui. Täytä tiedot itse tai kokeile uudelleen, kun paikallinen palvelu on käynnissä.";
            }
        } finally {
            clearTimeout(timeout);
            if (pendingScan === controller) {
                fields.disabled = false;
                pendingScan = null;
            }
        }
    }

    function toggleExamples() {
        const receipts = loadReceipts();
        if (!receipts) return;
        if (receipts.some(isExample)) {
            saveReceipts(receipts.filter(receipt => !isExample(receipt)));
            return;
        }
        const examples = [
            [0, 12.40, "K-Market"], [1, 5.90, "Lidl"], [4, 27.10, "Prisma"],
            [9, 8.25, "Alepa"], [16, 44.80, "Tokmanni"]
        ];
        for (const [daysAgo, amount, merchant] of examples) {
            const date = new Date();
            date.setDate(date.getDate() - daysAgo);
            receipts.push({
                id: "seed_" + daysAgo, receiptDate: localDate(date),
                createdAt: date.toISOString(), amount, merchant
            });
        }
        if (saveReceipts(receipts)) showSection("home");
    }

    navButtons.forEach(button => button.addEventListener("click", () => showSection(button.dataset.target)));
    el("goCompareBtn").addEventListener("click", () => showSection("compare"));
    el("addBtn").addEventListener("click", () => openReview(false));
    el("cancelBtn").addEventListener("click", () => showSection("home"));
    el("showAllBtn").addEventListener("click", () => {
        expanded = !expanded;
        renderAll();
    });
    compareButtons.forEach(button => button.addEventListener("click", () => {
        mode = button.dataset.mode;
        compareButtons.forEach(option => option.setAttribute("aria-pressed", String(option === button)));
        renderAll();
    }));

    if (localScan) {
        el("scanOptions").hidden = false;
        el("scanBtn").addEventListener("click", () => photo.click());
        photo.addEventListener("change", () => {
            const file = photo.files[0];
            photo.value = "";
            return readPhoto(file);
        });
    }

    el("tryBtn").addEventListener("click", toggleExamples);
    el("seedBtn").addEventListener("click", toggleExamples);
    el("resetBtn").addEventListener("click", () => {
        if (window.confirm("Poistetaanko kaikki tämän selaimen kuitit pysyvästi?")) saveReceipts([]);
    });

    try {
        quickMode.checked = localStorage.getItem(STORAGE_QUICKMODE) !== "0";
    } catch {
        quickMode.checked = true;
    }
    quickMode.addEventListener("change", () => {
        try {
            localStorage.setItem(STORAGE_QUICKMODE, quickMode.checked ? "1" : "0");
        } catch {
            showError("storageError", "Asetusta ei voitu tallentaa tähän selaimeen.");
        }
    });

    renderAll();
})();
