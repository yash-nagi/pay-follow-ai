const screens = ["dashboard", "invoices", "detail", "activity"];
const toast = document.getElementById("toast");
let toastTimer;
let currentInvoicePage = 1;
let currentDetailInvoiceNumber = "";
const idleTimeoutMinutes = 15;
let idleTimer;

document.getElementById("logout-form")?.addEventListener("submit", () => {
    clearTimeout(idleTimer);
    sessionStorage.clear();
    localStorage.removeItem("payfollow-auth");
});

function resetIdleTimer() {
    clearTimeout(idleTimer);
    idleTimer = setTimeout(async () => {
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
        if (!token) {
            window.location.replace("/Login");
            return;
        }

        try {
            await fetch("/Login/Logout", {
                method: "POST",
                headers: { "Content-Type": "application/x-www-form-urlencoded" },
                body: `__RequestVerificationToken=${encodeURIComponent(token)}`
            });
        } finally {
            window.location.replace("/Login");
        }
    }, idleTimeoutMinutes * 60 * 1000);
}

["click", "keydown", "mousemove", "scroll", "touchstart"].forEach(eventName => {
    window.addEventListener(eventName, resetIdleTimer, { passive: true });
});
resetIdleTimer();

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

async function openInvoice(invoiceId) {
    try {
        const response = await fetch(`/InvoiceDetail/Detail?number=${encodeURIComponent(invoiceId)}`);
        if (!response.ok) throw new Error("Unable to load invoice details.");
        const invoice = await response.json();
        currentDetailInvoiceNumber = invoice.number;
        document.getElementById("detail-title").textContent = invoice.number;
        document.getElementById("detail-customer").textContent = invoice.customerName;
        document.getElementById("detail-email").textContent = invoice.email;
        document.getElementById("detail-amount").textContent = formatInr(invoice.outstanding);
        document.getElementById("detail-score").textContent = invoice.score;
        document.getElementById("detail-score-days").textContent = invoice.scoreBreakdown.daysOverdue;
        document.getElementById("detail-score-value").textContent = invoice.scoreBreakdown.invoiceValue;
        document.getElementById("detail-score-response").textContent = invoice.scoreBreakdown.responseHistory;
        document.getElementById("detail-score-pattern").textContent = invoice.scoreBreakdown.paymentPattern;
        const status = document.getElementById("detail-status");
        status.textContent = invoice.status;
        status.className = `status ${getStatusClass(invoice.status)}`;
        applyScoreBasedReminderDefaults(invoice);
        document.getElementById("reminder-draft").value = createReminderDraft(invoice);
        renderFollowUpHistory(invoice.followUps);
        document.getElementById("ai-result").hidden = true;
        document.getElementById("customer-reply").value = "";
        showScreen("detail");
    } catch (error) {
        showToast(error.message);
    }
}

function applyScoreBasedReminderDefaults(invoice) {
    const score = Number(invoice.score) || 0;
    const reminderAt = new Date();

    if (score >= 70) {
        reminderAt.setDate(reminderAt.getDate() + 1);
        reminderAt.setHours(9, 0, 0, 0);
        document.getElementById("reminder-tone").value = "Firm";
        document.getElementById("reminder-instructions").value =
            "Send a firm, professional reminder and request a confirmed payment date.";
    } else if (score >= 40) {
        reminderAt.setDate(reminderAt.getDate() + 3);
        reminderAt.setHours(10, 0, 0, 0);
        document.getElementById("reminder-tone").value = "Friendly";
        document.getElementById("reminder-instructions").value =
            "Send a courteous reminder and ask the customer to confirm when payment will be made.";
    } else {
        reminderAt.setDate(reminderAt.getDate() + 7);
        reminderAt.setHours(10, 0, 0, 0);
        document.getElementById("reminder-tone").value = "Friendly";
        document.getElementById("reminder-instructions").value =
            "Send a low-pressure follow-up and keep the message concise.";
    }

    document.getElementById("reminder-scheduled-at").value =
        formatDateTimeLocal(reminderAt);
}

function formatDateTimeLocal(date) {
    const pad = value => String(value).padStart(2, "0");
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function createReminderDraft(invoice) {
    const dueDate = new Date(invoice.dueDate).toLocaleDateString("en-IN", {
        day: "numeric",
        month: "long",
        year: "numeric"
    });
    const tone = invoice.status === "Final notice"
        ? "final follow-up"
        : invoice.status === "Firm"
            ? "firm follow-up"
            : "friendly follow-up";

    return `Hi ${invoice.customerName} team,

This is a ${tone} regarding invoice ${invoice.number} for ${formatInr(invoice.outstanding)}, due on ${dueDate}. Please let us know when we can expect payment.

Regards,
PayFollow AI`;
}

function getStatusClass(status) {
    if (status === "Paid") return "status--paid";
    if (status === "Final notice") return "status--red";
    if (status === "Firm") return "status--amber";
    if (status === "Friendly") return "status--blue";
    return "status--not-due";
}

function renderFollowUpHistory(followUps) {
    const history = document.getElementById("invoice-followup-history");
    history.replaceChildren();

    if (!Array.isArray(followUps) || followUps.length === 0) {
        const item = document.createElement("li");
        item.innerHTML = "<strong>No follow-ups yet</strong><p>AI reminders will appear here when scheduled.</p>";
        history.append(item);
        return;
    }

    followUps.forEach(followUp => {
        const item = document.createElement("li");
        const date = followUp.scheduledAt || followUp.createdAt;
        const time = document.createElement("span");
        time.textContent = date ? new Date(date).toLocaleString() : "";
        const title = document.createElement("strong");
        title.textContent = `${followUp.type} · ${followUp.status}`;
        const message = document.createElement("p");
        message.textContent = followUp.message;
        item.append(time, title, message);
        history.append(item);
    });
}

async function aiSetReminder() {
    const scheduledAt = document.getElementById("reminder-scheduled-at").value;
    if (!scheduledAt) {
        showToast("Select a reminder date and time.");
        return;
    }

    const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
    try {
        const response = await fetch("/InvoiceDetail/AiSetReminder", {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": token
            },
            body: JSON.stringify({
                number: currentDetailInvoiceNumber,
                scheduledAt,
                tone: document.getElementById("reminder-tone").value,
                instructions: document.getElementById("reminder-instructions").value.trim()
            })
        });
        const result = await response.json();
        if (!response.ok) throw new Error(result.message || "The AI reminder could not be created.");

        const reminderDraft = document.getElementById("reminder-draft");
        reminderDraft.value = result.responseMessage || result.message;
        showToast(result.message);
        await refreshFollowUpHistory();
    } catch (error) {
        showToast(error.message);
    }
}

async function refreshFollowUpHistory() {
    if (!currentDetailInvoiceNumber) return;
    const response = await fetch(
        `/InvoiceDetail/Detail?number=${encodeURIComponent(currentDetailInvoiceNumber)}`
    );
    if (!response.ok) throw new Error("Unable to refresh invoice follow-ups.");
    const detail = await response.json();
    renderFollowUpHistory(detail.followUps);
}

async function recordInvoiceEvent(type, message, status = "Completed", tone = "") {
    const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
    const response = await fetch("/InvoiceDetail/RecordEvent", {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            "RequestVerificationToken": token
        },
        body: JSON.stringify({
            number: currentDetailInvoiceNumber,
            type,
            tone,
            message,
            status
        })
    });
    const result = await response.json();
    if (!response.ok) throw new Error(result.message || "Unable to save the invoice event.");
    await refreshFollowUpHistory();
}

function renderInvoiceRow(invoice) {
    const row = document.createElement("tr");
    const dueDate = invoice.dueDate.substring(0, 10);
    row.dataset.search = [
        invoice.customerName,
        invoice.contactName,
        invoice.email,
        invoice.number,
        invoice.amount,
        invoice.amountPaid,
        dueDate
    ].join(" ").toLowerCase();

    row.innerHTML = `
        <td><strong></strong></td>
        <td></td>
        <td></td>
        <td></td>
        <td></td>
        <td></td>
        <td></td>
        <td><button class="button button--small" type="button">Open</button></td>
    `;

    const cells = row.querySelectorAll("td");
    cells[0].querySelector("strong").textContent = invoice.customerName;
    cells[1].textContent = invoice.contactName;
    cells[2].textContent = invoice.email;
    cells[3].textContent = invoice.number;
    cells[4].textContent = formatInr(invoice.amount);
    cells[5].textContent = formatInr(invoice.amountPaid);
    cells[6].textContent = dueDate;
    cells[7].querySelector("button").addEventListener("click", () => openInvoice(invoice.number));

    invoiceDetails[invoice.number] = {
        customer: invoice.customerName,
        email: invoice.email,
        amount: formatInr(invoice.amount),
        status: invoice.status,
        statusClass: invoice.status === "Paid" ? "status--paid" : "status--not-due",
        score: "0"
    };

    return row;
}

async function loadInvoices(page = 1) {
    try {
        const response = await fetch(`/Home/Invoices?page=${page}`);
        if (!response.ok) throw new Error("Unable to load invoices.");
        const result = await response.json();
        currentInvoicePage = result.page;

        const body = document.getElementById("invoice-table-body");
        body.replaceChildren(...result.items.map(renderInvoiceRow));
        document.getElementById("invoice-count").textContent =
            `${result.totalCount} invoices · Page ${result.page} of ${result.totalPages}`;

        renderPagination(result);
    } catch (error) {
        showToast(error.message);
    }
}

function renderPagination(result) {
    const pagination = document.getElementById("invoice-pagination");
    pagination.replaceChildren();

    const previous = document.createElement("button");
    previous.className = "pagination__button";
    previous.textContent = "Previous";
    previous.disabled = result.page <= 1;
    previous.addEventListener("click", () => loadInvoices(result.page - 1));

    const status = document.createElement("span");
    status.className = "pagination__status";
    status.textContent = `${result.page} / ${result.totalPages}`;

    const next = document.createElement("button");
    next.className = "pagination__button";
    next.textContent = "Next";
    next.disabled = result.page >= result.totalPages;
    next.addEventListener("click", () => loadInvoices(result.page + 1));

    pagination.append(previous, status, next);
}

async function loadPriorityInvoices() {
    try {
        const response = await fetch("/Home/PriorityInvoices");
        if (!response.ok) throw new Error("Unable to load priority invoices.");
        const items = await response.json();
        const topPriorityButton = document.getElementById("review-top-priority");
        if (topPriorityButton && items.length > 0) {
            topPriorityButton.dataset.detail = items[0].number;
        }
        const body = document.getElementById("priority-table-body");
        body.replaceChildren(...items.map(invoice => {
            const row = document.createElement("tr");
            row.innerHTML = `
                <td><strong></strong><span class="cell-sub"></span></td>
                <td></td>
                <td></td>
                <td><span class="score score--medium"></span></td>
                <td><span class="status status--not-due"></span></td>
                <td><button class="button button--small" type="button">Open</button></td>
            `;
            const cells = row.querySelectorAll("td");
            const dueDate = invoice.dueDate.substring(0, 10);
            const daysOverdue = Math.max(0, Math.floor((Date.now() - new Date(dueDate)) / 86400000));
            cells[0].querySelector("strong").textContent = invoice.customerName;
            cells[0].querySelector(".cell-sub").textContent = `${invoice.number} · Due ${dueDate}`;
            cells[1].textContent = formatInr(invoice.amount);
            cells[2].textContent = daysOverdue;
            const scoreElement = cells[3].querySelector(".score");
            scoreElement.textContent = invoice.score;
            scoreElement.className = `score ${invoice.score >= 70 ? "score--high" : "score--medium"}`;
            cells[4].querySelector(".status").textContent = invoice.status;
            cells[5].querySelector("button").addEventListener("click", () => openInvoice(invoice.number));
            invoiceDetails[invoice.number] = {
                customer: invoice.customerName,
                email: invoice.email,
                amount: formatInr(invoice.amount),
                status: invoice.status,
                statusClass: "status--not-due",
                score: invoice.score.toString()
            };
            return row;
        }));
    } catch (error) {
        showToast(error.message);
    }
}

async function loadDashboard() {
        try {
            const [summaryResponse, insightResponse] = await Promise.all([
                fetch("/Home/DashboardSummary"),
                fetch("/Home/AiInsights")
            ]);

            if (!summaryResponse.ok) throw new Error("Unable to load dashboard totals.");
            const summary = await summaryResponse.json();
            const ages = [
                summary.overdue1To15Days,
                summary.overdue16To45Days,
                summary.overdue46PlusDays
            ];
            const maxAge = Math.max(...ages, 1);

            document.getElementById("total-outstanding").textContent = formatInr(summary.totalOutstanding);
            document.getElementById("open-invoice-count").textContent =
                `${summary.openInvoiceCount} open invoice${summary.openInvoiceCount === 1 ? "" : "s"}`;
            document.getElementById("overdue-total").textContent = formatInr(summary.overdue);
            document.getElementById("overdue-count").textContent =
                `${summary.overdueInvoiceCount} invoice${summary.overdueInvoiceCount === 1 ? "" : "s"} past due`;
            document.getElementById("ready-to-chase").textContent = formatInr(summary.readyToChase);
            document.getElementById("ready-to-chase-count").textContent =
                `${summary.readyToChaseCount} recommended action${summary.readyToChaseCount === 1 ? "" : "s"}`;
            document.getElementById("overdue-age-total").textContent =
                `${formatInr(summary.overdue)} overdue`;
            ages.forEach((amount, index) => {
                document.getElementById(`age-amount-${index + 1}`).textContent = formatInr(amount);
                document.getElementById(`age-bar-${index + 1}`).style.width =
                    `${amount === 0 ? 0 : Math.max((amount / maxAge) * 100, 3)}%`;
            });

            if (insightResponse.ok) {
                const insight = await insightResponse.json();
                document.getElementById("ai-insight-message").textContent =
                    insight.message || "AI insights are temporarily unavailable. Please try again later.";
            } else {
                document.getElementById("ai-insight-message").textContent =
                    "AI insights are temporarily unavailable. Please try again later.";
            }
    } catch (error) {
        showToast(error.message);
    }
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

document.getElementById("csv-file").addEventListener("change", async event => {
    const file = event.target.files[0];
    if (!file) return;
    const message = document.getElementById("import-message");
    const formData = new FormData();
    formData.append("file", file);
    const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
    formData.append("__RequestVerificationToken", token);

    message.classList.remove("import-message--error");
    message.textContent = `Importing ${file.name}...`;
    message.hidden = false;
    try {
        const response = await fetch("/Home/ImportInvoices", {
            method: "POST",
            body: formData
        });
        const result = await response.json();
        if (!response.ok) throw new Error(result.message || "Import failed.");

        message.classList.remove("import-message--error");
        message.textContent = result.message;
        appendImportedInvoices(result.invoices);
        loadInvoices(currentInvoicePage);
        loadPriorityInvoices();
        addActivity("CSV import completed", `${file.name} · ${result.imported} imported · ${result.duplicates} duplicates`);
        showToast("CSV import completed");
    } catch (error) {
        message.classList.add("import-message--error");
        message.textContent = error.message;
        showToast(error.message);
    } finally {
        event.target.value = "";
    }
});

function appendImportedInvoices(invoices) {
    if (!Array.isArray(invoices)) return;

    const tableBody = document.querySelector("#invoice-table tbody");
    invoices.forEach(invoice => {
        const dueDate = invoice.dueDate.substring(0, 10);
        invoiceDetails[invoice.invoiceNumber] = {
            customer: invoice.customerName,
            email: invoice.email,
            amount: formatInr(invoice.amount),
            status: "Not due",
            statusClass: "status--not-due",
            score: "0"
        };
        const row = document.createElement("tr");
        row.dataset.search = [
            invoice.customerName,
            invoice.contactName,
            invoice.email,
            invoice.invoiceNumber,
            invoice.amount,
            invoice.amountPaid,
            dueDate
        ].join(" ").toLowerCase();

        row.innerHTML = `
            <td><strong></strong></td>
            <td></td>
            <td></td>
            <td></td>
            <td></td>
            <td></td>
            <td></td>
            <td><button class="button button--small" type="button">Open</button></td>
        `;

        const cells = row.querySelectorAll("td");
        cells[0].querySelector("strong").textContent = invoice.customerName;
        cells[1].textContent = invoice.contactName;
        cells[2].textContent = invoice.email;
        cells[3].textContent = invoice.invoiceNumber;
        cells[4].textContent = formatInr(invoice.amount);
        cells[5].textContent = formatInr(invoice.amountPaid);
        cells[6].textContent = dueDate;
        cells[7].querySelector("button").addEventListener("click", () => openInvoice(invoice.invoiceNumber));
        tableBody.prepend(row);
    });
}

function formatInr(amount) {
    return new Intl.NumberFormat("en-IN", {
        style: "currency",
        currency: "INR",
        maximumFractionDigits: 2
    }).format(amount);
}

loadInvoices();
loadPriorityInvoices();
loadDashboard();

document.getElementById("approve-send").addEventListener("click", async () => {
    const draft = document.getElementById("reminder-draft").value.trim();
    if (!draft) {
        showToast("Write a reminder before approving.");
        return;
    }
    const invoiceId = document.getElementById("detail-title").textContent;
    try {
        const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
        const response = await fetch("/InvoiceDetail/ApproveAndSend", {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": token
            },
            body: JSON.stringify({
                number: invoiceId,
                message: draft,
                tone: document.getElementById("reminder-tone").value
            })
        });
        const result = await response.json();
        if (!response.ok) throw new Error(result.message || "The email could not be sent.");

        addActivity("Reminder sent", `${invoiceId} · Approved draft sent`);
        await refreshFollowUpHistory();
        showToast(result.message);
    } catch (error) {
        showToast(error.message);
    }
});

document.getElementById("ai-set-reminder").addEventListener("click", aiSetReminder);

document.getElementById("edit-draft").addEventListener("click", () => {
    const draft = document.getElementById("reminder-draft");
    draft.focus();
    showToast("Draft is ready to edit.");
});

document.getElementById("mark-paid").addEventListener("click", async () => {
    const invoiceId = document.getElementById("detail-title").textContent;
    const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
    try {
        const response = await fetch("/InvoiceDetail/MarkAsPaid", {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": token
            },
            body: JSON.stringify({ number: invoiceId })
        });
        const result = await response.json();
        if (!response.ok) throw new Error(result.message || "Unable to mark the invoice as paid.");

        const status = document.getElementById("detail-status");
        status.textContent = result.status;
        status.className = "status status--paid";
        document.getElementById("detail-amount").textContent = formatInr(result.outstanding);
        addActivity("Payment marked", `${invoiceId} · Marked as paid`);
        if (result.followUp) {
            await refreshFollowUpHistory();
        }
        showToast(result.message);

        await Promise.all([
            loadInvoices(currentInvoicePage),
            loadPriorityInvoices(),
            loadDashboard()
        ]);
        await openInvoice(invoiceId);
    } catch (error) {
        showToast(error.message);
    }
});

document.getElementById("analyse-reply").addEventListener("click", async () => {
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
    try {
        await recordInvoiceEvent(
            "Reply analysed",
            resultText.textContent,
            "Completed"
        );
    } catch (error) {
        showToast(error.message);
    }
});

document.getElementById("confirm-promise").addEventListener("click", async () => {
    const invoiceId = document.getElementById("detail-title").textContent;
    try {
        await recordInvoiceEvent(
            "Promise confirmed",
            `${invoiceId} · Customer payment promise saved after explicit approval`,
            "Confirmed"
        );
        addActivity("Promise confirmed", `${invoiceId} · Saved only after explicit approval`, "✓", "activity-icon--teal");
        showToast("Promise confirmed and saved.");
    } catch (error) {
        showToast(error.message);
    }
});
