const screens = ["dashboard", "invoices", "detail", "activity"];
const toast = document.getElementById("toast");
let toastTimer;

const invoiceDetails = {
    "INV-1042": { customer: "Arun Textile Works", email: "accounts@aruntextile.example", amount: "₹82,500", status: "Firm", statusClass: "status--amber", score: "92" },
    "INV-1038": { customer: "Meera Foods Pvt Ltd", email: "finance@meerafoods.example", amount: "₹64,000", status: "Final notice", statusClass: "status--red", score: "89" },
    "INV-1035": { customer: "Northstar Retail", email: "accounts@northstar.example", amount: "₹45,750", status: "Friendly", statusClass: "status--blue", score: "76" },
    "INV-1032": { customer: "Kaveri Organics", email: "billing@kaveri.example", amount: "₹38,000", status: "Promised", statusClass: "status--promised", score: "81" },
    "INV-1029": { customer: "Bluehill Interiors", email: "accounts@bluehill.example", amount: "₹72,000", status: "Disputed", statusClass: "status--grey", score: "68" },
    "INV-1024": { customer: "Studio Nine", email: "finance@studionine.example", amount: "₹29,500", status: "Paid", statusClass: "status--paid", score: "0" }
};

function showToast(message) {
    clearTimeout(toastTimer);
    toast.textContent = message;
    toast.classList.add("visible");
    toastTimer = setTimeout(() => toast.classList.remove("visible"), 3200);
}

function showScreen(screen) {
    if (!screens.includes(screen)) return;
    screens.forEach(name => {
        const panel = document.getElementById(`${name}-screen`);
        if (panel) panel.hidden = name !== screen;
    });
    document.querySelectorAll(".nav-link").forEach(link => {
        link.classList.toggle("active", link.dataset.screen === screen);
    });
    window.scrollTo({ top: 0, behavior: "smooth" });
}

function openInvoice(invoiceId) {
    const invoice = invoiceDetails[invoiceId];
    if (!invoice) return;
    document.getElementById("detail-title").textContent = invoiceId;
    document.getElementById("detail-customer").textContent = invoice.customer;
    document.getElementById("detail-email").textContent = invoice.email;
    document.getElementById("detail-amount").textContent = invoice.amount;
    document.getElementById("detail-score").textContent = invoice.score;
    const status = document.getElementById("detail-status");
    status.textContent = invoice.status;
    status.className = `status ${invoice.statusClass}`;
    document.getElementById("ai-result").hidden = true;
    document.getElementById("customer-reply").value = "";
    showScreen("detail");
}

function addActivity(title, detail, icon = "✓", style = "activity-icon--teal") {
    const list = document.getElementById("activity-list");
    const item = document.createElement("div");
    item.className = "activity-item";
    const iconElement = document.createElement("span");
    iconElement.className = `activity-icon ${style}`;
    iconElement.textContent = icon;
    const content = document.createElement("div");
    const heading = document.createElement("strong");
    heading.textContent = title;
    const description = document.createElement("p");
    description.textContent = detail;
    content.append(heading, description);
    const time = document.createElement("time");
    time.textContent = "Just now";
    item.append(iconElement, content, time);
    list.prepend(item);
    const count = list.querySelectorAll(".activity-item").length;
    document.getElementById("activity-count").textContent = `${count} actions`;
}

document.querySelectorAll("[data-screen]").forEach(control => {
    control.addEventListener("click", event => {
        event.preventDefault();
        showScreen(control.dataset.screen);
    });
});

document.querySelectorAll("[data-detail]").forEach(control => {
    control.addEventListener("click", event => {
        event.preventDefault();
        openInvoice(control.dataset.detail);
    });
});

document.getElementById("invoice-search").addEventListener("input", event => {
    const query = event.target.value.trim().toLowerCase();
    let visible = 0;
    document.querySelectorAll("#invoice-table tbody tr").forEach(row => {
        const matches = row.dataset.search.includes(query);
        row.hidden = !matches;
        if (matches) visible++;
    });
    document.getElementById("invoice-count").textContent =
        `${visible} invoice${visible === 1 ? "" : "s"} shown`;
});

document.getElementById("import-button").addEventListener("click", () => {
    document.getElementById("csv-file").click();
});

document.getElementById("csv-file").addEventListener("change", event => {
    const file = event.target.files[0];
    if (!file) return;
    const message = document.getElementById("import-message");
    message.textContent = `Import ready: ${file.name}. 6 sample invoices were reviewed; 0 duplicates found.`;
    message.hidden = false;
    addActivity("CSV import completed", `${file.name} · 6 invoices reviewed · 0 duplicates`);
    showToast("CSV import completed");
});

document.getElementById("approve-send").addEventListener("click", () => {
    const draft = document.getElementById("reminder-draft").value.trim();
    if (!draft) {
        showToast("Write a reminder before approving.");
        return;
    }
    const invoiceId = document.getElementById("detail-title").textContent;
    addActivity("Reminder sent", `${invoiceId} · Approved draft sent`);
    showToast("Approved reminder sent.");
});

document.getElementById("edit-draft").addEventListener("click", () => {
    const draft = document.getElementById("reminder-draft");
    draft.focus();
    showToast("Draft is ready to edit.");
});

document.getElementById("mark-paid").addEventListener("click", () => {
    const invoiceId = document.getElementById("detail-title").textContent;
    const status = document.getElementById("detail-status");
    status.textContent = "Paid";
    status.className = "status status--paid";
    addActivity("Payment marked", `${invoiceId} · Marked as paid`);
    showToast(`${invoiceId} marked as paid.`);
});

document.getElementById("analyse-reply").addEventListener("click", () => {
    const reply = document.getElementById("customer-reply").value.trim();
    const result = document.getElementById("ai-result");
    const resultText = document.getElementById("ai-result-text");
    if (!reply) {
        showToast("Paste a customer reply to analyse.");
        return;
    }
    const promiseWords = /(will pay|pay by|promise|payment on|on 30|by 30)/i;
    if (promiseWords.test(reply)) {
        resultText.textContent = "A payment promise was detected. Review the date and amount before confirming it.";
    } else {
        resultText.textContent = "No clear payment promise was detected. Continue the conversation rather than recording a commitment.";
    }
    result.hidden = false;
});

document.getElementById("confirm-promise").addEventListener("click", () => {
    const invoiceId = document.getElementById("detail-title").textContent;
    addActivity("Promise confirmed", `${invoiceId} · Saved only after explicit approval`, "✓", "activity-icon--teal");
    showToast("Promise confirmed and saved.");
});
