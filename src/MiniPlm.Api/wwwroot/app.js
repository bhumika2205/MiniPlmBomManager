const state = {
  parts: [],
  edges: [],
  ecrs: [],
  audit: []
};

const fmtCurrency = (v) => "₹" + Number(v || 0).toLocaleString("en-IN", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const fmtDate = (iso) => new Date(iso).toLocaleString("en-IN", { dateStyle: "medium", timeStyle: "short" });
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

function showToast(msg, type = "info") {
  const el = document.getElementById("toast");
  el.textContent = msg;
  el.className = `toast ${type}`;
  clearTimeout(showToast._t);
  showToast._t = setTimeout(() => el.classList.add("hidden"), 4200);
}

async function api(url, options = {}) {
  const res = await fetch(url, {
    headers: { "Content-Type": "application/json", ...(options.headers || {}) },
    ...options
  });
  if (res.status === 204) return null;
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    const msg = data.message || data.title || `Request failed (${res.status})`;
    const err = new Error(msg);
    err.payload = data;
    throw err;
  }
  return data;
}

async function loadAll() {
  try {
    const [stats, parts, edges, ecrs, audit] = await Promise.all([
      api("/api/parts/stats"),
      api("/api/parts"),
      api("/api/bom/edges"),
      api("/api/changerequests"),
      api("/api/auditlogs?take=100")
    ]);
    state.parts = parts;
    state.edges = edges;
    state.ecrs = ecrs;
    state.audit = audit;

    document.getElementById("kpiParts").textContent = stats.totalParts;
    document.getElementById("kpiReleased").textContent = stats.releasedParts;
    document.getElementById("kpiWip").textContent = stats.inDesignParts + stats.inReviewParts;
    document.getElementById("kpiLinks").textContent = stats.totalBomLinks;
    document.getElementById("kpiPendingEcrs").textContent = stats.pendingEcrs;
    document.getElementById("kpiRevisions").textContent = stats.totalRevisions;

    populateSelects();
    renderParts();
    renderEdges();
    renderEcrs();
    renderAudit();
    await Promise.all([loadBomTree(), loadImpact()]);
  } catch (err) {
    showToast("Failed to load PLM data: " + err.message, "error");
  }
}

function populateSelects() {
  const buildOpts = (selectedVal, filterFn = () => true) =>
    state.parts.filter(filterFn)
      .map((p) => `<option value="${p.id}" ${String(p.id) === String(selectedVal) ? "selected" : ""}>${esc(p.partNumber)} — ${esc(p.name)} (${esc(p.status)})</option>`)
      .join("");

  const bomRoot = document.getElementById("bomRootSelect");
  const prevRoot = bomRoot.value || (state.parts.find((p) => p.partNumber === "ASM-1001")?.id ?? state.parts[0]?.id);
  bomRoot.innerHTML = buildOpts(prevRoot);

  const edgeParent = document.getElementById("edgeParentSelect");
  const edgeChild = document.getElementById("edgeChildSelect");
  const prevParent = edgeParent.value || (state.parts.find((p) => p.partNumber === "ASM-1002")?.id ?? state.parts[0]?.id);
  const prevChild = edgeChild.value || (state.parts.find((p) => p.partNumber === "ASM-1001")?.id ?? state.parts[0]?.id);
  edgeParent.innerHTML = buildOpts(prevParent);
  edgeChild.innerHTML = buildOpts(prevChild);

  const impactSel = document.getElementById("impactPartSelect");
  const prevImpact = impactSel.value || (state.parts.find((p) => p.partNumber === "CMP-2006")?.id ?? state.parts[0]?.id);
  impactSel.innerHTML = buildOpts(prevImpact);

  const ecrSel = document.getElementById("ecrPartSelect");
  const prevEcr = ecrSel.value || (state.parts.find((p) => p.status === "Released")?.id ?? state.parts[0]?.id);
  ecrSel.innerHTML = buildOpts(prevEcr, (p) => p.status !== "Obsolete");
}

function renderParts() {
  const q = document.getElementById("partSearch").value.trim().toLowerCase();
  const st = document.getElementById("partStatusFilter").value;
  const ty = document.getElementById("partTypeFilter").value;

  const filtered = state.parts.filter((p) => {
    const matchQ = !q || p.partNumber.toLowerCase().includes(q) || p.name.toLowerCase().includes(q);
    const matchS = !st || p.status === st;
    const matchT = !ty || p.type === ty;
    return matchQ && matchS && matchT;
  });

  const tbody = document.getElementById("partsTableBody");
  if (!filtered.length) {
    tbody.innerHTML = `<tr><td colspan="9" style="text-align:center;color:#64748b;padding:24px;">No parts match your filter.</td></tr>`;
    return;
  }

  tbody.innerHTML = filtered.map((p) => {
    const transBtns = p.allowedTransitions.map((next) =>
      `<button class="btn btn-sm btn-ghost-dark" onclick="transitionPart(${p.id}, '${next}')">&rarr; ${next}</button>`
    ).join("");
    const delBtn = p.canDelete
      ? `<button class="btn btn-sm btn-danger" onclick="deletePart(${p.id}, '${esc(p.partNumber)}')">Del</button>`
      : "";

    return `
      <tr>
        <td><button class="part-link" onclick="openPartDetail(${p.id})">${esc(p.partNumber)}</button></td>
        <td><strong>${esc(p.name)}</strong></td>
        <td>${esc(p.type)}</td>
        <td class="mono">${esc(p.currentRevision)}</td>
        <td><span class="badge badge-${esc(p.status)}">${esc(p.status)}</span></td>
        <td class="num">${fmtCurrency(p.directUnitCost)}</td>
        <td class="num"><strong>${fmtCurrency(p.rollupUnitCost)}</strong></td>
        <td class="num">${Number(p.rollupWeightKg).toFixed(2)}</td>
        <td><div class="actions-cell">${transBtns}${delBtn}</div></td>
      </tr>`;
  }).join("");
}

window.transitionPart = async (id, targetStatus) => {
  try {
    await api(`/api/parts/${id}/transition`, {
      method: "POST",
      body: JSON.stringify({ targetStatus, performedBy: "Bhumika Pise" })
    });
    showToast(`Lifecycle transitioned to ${targetStatus}.`, "success");
    await loadAll();
  } catch (err) {
    showToast(err.message, "error");
  }
};

window.deletePart = async (id, code) => {
  if (!confirm(`Delete InDesign part ${code}?`)) return;
  try {
    await api(`/api/parts/${id}`, { method: "DELETE" });
    showToast(`Deleted ${code}.`, "success");
    await loadAll();
  } catch (err) {
    showToast(err.message, "error");
  }
};

window.openPartDetail = async (id) => {
  try {
    const d = await api(`/api/parts/${id}`);
    const p = d.part;
    document.getElementById("detailTitle").textContent = `${p.partNumber} — ${p.name}`;
    const revsHtml = d.revisions.map((r) => `
      <tr>
        <td class="mono"><strong>${esc(r.revisionCode)}</strong></td>
        <td>${esc(r.changeSummary)}</td>
        <td class="num">${fmtCurrency(r.unitCostSnapshot)}</td>
        <td class="num">${Number(r.weightKgSnapshot).toFixed(2)} kg</td>
        <td>${esc(r.author)}</td>
        <td>${fmtDate(r.createdAtUtc)}</td>
      </tr>`).join("");

    document.getElementById("detailBody").innerHTML = `
      <div class="rollup-summary">
        <span>Status: <span class="badge badge-${esc(p.status)}">${esc(p.status)}</span></span>
        <span>Revision: <strong class="mono">${esc(p.currentRevision)}</strong></span>
        <span>Direct Cost: <strong>${fmtCurrency(p.directUnitCost)}</strong></span>
        <span>Roll-up Cost: <strong>${fmtCurrency(p.rollupUnitCost)}</strong></span>
        <span>Children: <strong>${d.directChildCount}</strong></span>
        <span>Parents: <strong>${d.directParentCount}</strong></span>
      </div>
      <p style="margin:6px 0 12px;color:#334155;">${esc(p.description || "No description provided.")}</p>
      <p class="helper-text">${p.canEditDirectly ? "State Pattern: Direct editing is ALLOWED in InDesign state." : "State Pattern: Direct editing is LOCKED. Use an ECR to create a new revision."}</p>
      <h3 class="sub-heading">Immutable Revision History</h3>
      <table class="data-table compact">
        <thead><tr><th>Rev</th><th>Summary</th><th class="num">Cost</th><th class="num">Weight</th><th>Author</th><th>Date</th></tr></thead>
        <tbody>${revsHtml}</tbody>
      </table>`;
    document.getElementById("detailModal").classList.remove("hidden");
  } catch (err) {
    showToast(err.message, "error");
  }
};

async function loadBomTree() {
  const rootId = document.getElementById("bomRootSelect").value;
  if (!rootId) return;
  try {
    const [tree, rollup] = await Promise.all([
      api(`/api/bom/tree/${rootId}`),
      api(`/api/bom/rollup/${rootId}`)
    ]);

    document.getElementById("bomRollupBar").innerHTML = `
      <span>Total Roll-up Cost: <strong>${fmtCurrency(rollup.totalUnitCost)}</strong></span>
      <span>Total Weight: <strong>${Number(rollup.totalWeightKg).toFixed(2)} kg</strong></span>
      <span>Unique Components: <strong>${rollup.uniqueComponentCount}</strong></span>
      <span>Max Depth: <strong>${rollup.maxDepth}</strong></span>`;

    document.getElementById("bomTreeContainer").innerHTML = renderTreeNode(tree, true);
  } catch (err) {
    showToast(err.message, "error");
  }
}

function renderTreeNode(node, isRoot = false) {
  const childrenHtml = (node.children || []).map((c) => renderTreeNode(c, false)).join("");
  return `
    <div class="tree-node ${isRoot ? "tree-root" : ""}">
      <div class="tree-row level-${Math.min(node.level, 3)}">
        <div>
          <span class="qty-pill">x${node.quantityPerParent}</span>
          <strong class="mono" style="margin-left:6px;">${esc(node.partNumber)}</strong>
          <span>${esc(node.name)}</span>
          <span class="badge badge-${esc(node.status)}" style="margin-left:6px;">${esc(node.status)}</span>
        </div>
        <div class="tree-meta">
          <span>${esc(node.revision)}</span>
          <span>Unit: ${fmtCurrency(node.rollupUnitCost)}</span>
          <strong>Ext: ${fmtCurrency(node.extendedCost)}</strong>
        </div>
      </div>
      ${childrenHtml}
    </div>`;
}

function renderEdges() {
  const list = document.getElementById("edgeList");
  if (!state.edges.length) {
    list.innerHTML = `<div class="helper-text">No BOM links yet.</div>`;
    return;
  }
  list.innerHTML = state.edges.map((e) => `
    <div class="mini-item">
      <span><strong class="mono">${esc(e.parentPartNumber)}</strong> &rarr; <strong class="mono">${esc(e.childPartNumber)}</strong> (x${e.quantity}) ${e.referenceNote ? `&bull; <em>${esc(e.referenceNote)}</em>` : ""}</span>
      <button class="btn btn-sm btn-ghost-dark" onclick="removeEdge(${e.id})">Remove</button>
    </div>`).join("");
}

window.removeEdge = async (edgeId) => {
  try {
    await api(`/api/bom/edges/${edgeId}`, { method: "DELETE" });
    showToast("BOM link removed.", "success");
    await loadAll();
  } catch (err) {
    showToast(err.message, "error");
  }
};

async function loadImpact() {
  const id = document.getElementById("impactPartSelect").value;
  if (!id) return;
  try {
    const [impact, sqlRows] = await Promise.all([
      api(`/api/parts/${id}/impact`),
      api(`/api/parts/${id}/where-used-sql`)
    ]);

    document.getElementById("impactSummary").innerHTML = `
      <div class="risk-meter risk-${esc(impact.riskLevel)}">${impact.riskScore}</div>
      <div style="flex:1;">
        <div style="display:flex;gap:8px;align-items:center;margin-bottom:4px;">
          <strong>Change Impact Risk:</strong>
          <span class="badge badge-${esc(impact.riskLevel)}">${esc(impact.riskLevel)} (${impact.riskScore}/100)</span>
        </div>
        <p style="margin:0;color:#334155;">${esc(impact.summary)}</p>
      </div>`;

    const bfsBody = document.getElementById("impactBfsBody");
    bfsBody.innerHTML = impact.affectedAssemblies.length
      ? impact.affectedAssemblies.map((a) => `
          <tr>
            <td class="mono"><strong>${esc(a.partNumber)}</strong></td>
            <td>${esc(a.name)}</td>
            <td><span class="badge badge-${esc(a.status)}">${esc(a.status)}</span></td>
            <td class="num">${a.distanceLevel}</td>
            <td class="num"><strong>${a.cumulativeQuantityNeeded}</strong></td>
          </tr>`).join("")
      : `<tr><td colspan="5" style="text-align:center;color:#64748b;padding:16px;">Not used in any parent assembly.</td></tr>`;

    const sqlBody = document.getElementById("impactSqlBody");
    sqlBody.innerHTML = sqlRows.length
      ? sqlRows.map((r) => `
          <tr>
            <td class="mono"><strong>${esc(r.partNumber)}</strong></td>
            <td>${esc(r.name)}</td>
            <td class="num">${r.depth}</td>
            <td class="num"><strong>${r.pathQty}</strong></td>
          </tr>`).join("")
      : `<tr><td colspan="4" style="text-align:center;color:#64748b;padding:16px;">No parent rows returned by SQL CTE.</td></tr>`;
  } catch (err) {
    showToast(err.message, "error");
  }
}

function renderEcrs() {
  const wrap = document.getElementById("ecrList");
  if (!state.ecrs.length) {
    wrap.innerHTML = `<div class="helper-text">No change requests submitted yet.</div>`;
    return;
  }

  wrap.innerHTML = state.ecrs.map((c) => {
    const proposed = [
      c.proposedUnitCost != null ? `Cost → ${fmtCurrency(c.proposedUnitCost)}` : null,
      c.proposedWeightKg != null ? `Weight → ${c.proposedWeightKg} kg` : null,
      c.proposedName ? `Name → ${c.proposedName}` : null
    ].filter(Boolean).join(" | ");

    const actions = c.status === "Pending"
      ? `<div class="ecr-actions">
           <button class="btn btn-sm btn-success" onclick="reviewEcr(${c.id}, 'approve')">Approve &amp; Bump Rev</button>
           <button class="btn btn-sm btn-danger" onclick="reviewEcr(${c.id}, 'reject')">Reject</button>
         </div>`
      : `<div class="helper-text" style="margin:6px 0 0;">Reviewed by <strong>${esc(c.reviewer)}</strong>${c.resultingRevision ? ` &bull; New Revision: <strong class="mono">${esc(c.resultingRevision)}</strong>` : ""} &mdash; ${esc(c.reviewNotes)}</div>`;

    return `
      <div class="ecr-card">
        <div class="ecr-head">
          <div>
            <strong class="mono">${esc(c.ecrNumber)}</strong>
            <span class="badge badge-${esc(c.priority)}" style="margin-left:6px;">${esc(c.priority)}</span>
          </div>
          <span class="badge badge-${esc(c.status)}">${esc(c.status)}</span>
        </div>
        <div class="ecr-title">${esc(c.title)}</div>
        <p class="ecr-desc">${esc(c.reason)}</p>
        <div class="ecr-meta">
          <span>Part: <strong class="mono">${esc(c.partNumber)}</strong> (${esc(c.currentRevision)})</span>
          <span>By: ${esc(c.requestedBy)}</span>
          ${proposed ? `<span>Proposed: <strong>${esc(proposed)}</strong></span>` : ""}
        </div>
        ${actions}
      </div>`;
  }).join("");
}

window.reviewEcr = async (id, action) => {
  const notes = action === "approve"
    ? "Verified impact analysis and approved for release."
    : prompt("Reason for rejecting this ECR:", "Needs further thermal validation");
  if (action === "reject" && notes === null) return;

  try {
    const res = await api(`/api/changerequests/${id}/${action}`, {
      method: "POST",
      body: JSON.stringify({ reviewer: "Engineering Lead", reviewNotes: notes })
    });
    showToast(
      action === "approve"
        ? `Approved ${res.ecrNumber}! Part bumped to ${res.resultingRevision}.`
        : `Rejected ${res.ecrNumber}.`,
      "success"
    );
    await loadAll();
  } catch (err) {
    showToast(err.message, "error");
  }
};

function renderAudit() {
  const body = document.getElementById("auditTableBody");
  body.innerHTML = state.audit.map((a) => `
    <tr>
      <td style="white-space:nowrap;">${fmtDate(a.timestampUtc)}</td>
      <td>${esc(a.entityType)}</td>
      <td class="mono"><strong>${esc(a.entityCode)}</strong></td>
      <td><span class="badge badge-info">${esc(a.action)}</span></td>
      <td>${esc(a.details)}</td>
      <td>${esc(a.performedBy)}</td>
    </tr>`).join("");
}

// ---------- Wire Event Listeners ----------
document.querySelectorAll(".tab").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".tab").forEach((b) => b.classList.remove("active"));
    document.querySelectorAll(".panel").forEach((p) => p.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add("active");
  });
});

["partSearch", "partStatusFilter", "partTypeFilter"].forEach((id) =>
  document.getElementById(id).addEventListener("input", renderParts)
);
document.getElementById("bomRootSelect").addEventListener("change", loadBomTree);
document.getElementById("impactPartSelect").addEventListener("change", loadImpact);
document.getElementById("btnRefreshAudit").addEventListener("click", loadAll);

// Add BOM Edge (with Cycle Alert display)
document.getElementById("addEdgeForm").addEventListener("submit", async (e) => {
  e.preventDefault();
  const alertBox = document.getElementById("cycleAlert");
  alertBox.classList.add("hidden");
  try {
    await api("/api/bom/edges", {
      method: "POST",
      body: JSON.stringify({
        parentPartId: Number(document.getElementById("edgeParentSelect").value),
        childPartId: Number(document.getElementById("edgeChildSelect").value),
        quantity: Number(document.getElementById("edgeQty").value),
        referenceNote: document.getElementById("edgeNote").value,
        performedBy: "Bhumika Pise"
      })
    });
    document.getElementById("edgeNote").value = "";
    showToast("BOM link added (DAG cycle check passed).", "success");
    await loadAll();
  } catch (err) {
    alertBox.textContent = err.message;
    alertBox.classList.remove("hidden");
    showToast(err.message, "error");
  }
});

// Submit ECR
document.getElementById("newEcrForm").addEventListener("submit", async (e) => {
  e.preventDefault();
  const costRaw = document.getElementById("ecrCost").value;
  const wtRaw = document.getElementById("ecrWeight").value;
  try {
    const created = await api("/api/changerequests", {
      method: "POST",
      body: JSON.stringify({
        partId: Number(document.getElementById("ecrPartSelect").value),
        title: document.getElementById("ecrTitle").value,
        reason: document.getElementById("ecrReason").value,
        requestedBy: document.getElementById("ecrRequester").value,
        priority: document.getElementById("ecrPriority").value,
        proposedUnitCost: costRaw !== "" ? Number(costRaw) : null,
        proposedWeightKg: wtRaw !== "" ? Number(wtRaw) : null
      })
    });
    e.target.reset();
    document.getElementById("ecrRequester").value = "Bhumika Pise";
    showToast(`Submitted ${created.ecrNumber}.`, "success");
    await loadAll();
  } catch (err) {
    showToast(err.message, "error");
  }
});

// New Part Modal
const newPartModal = document.getElementById("newPartModal");
const toggleNewPart = (show) => newPartModal.classList.toggle("hidden", !show);
document.getElementById("btnOpenNewPart").addEventListener("click", () => toggleNewPart(true));
document.getElementById("btnCloseNewPart").addEventListener("click", () => toggleNewPart(false));
document.getElementById("btnCancelNewPart").addEventListener("click", () => toggleNewPart(false));
document.getElementById("btnCloseDetail").addEventListener("click", () =>
  document.getElementById("detailModal").classList.add("hidden")
);

document.getElementById("newPartForm").addEventListener("submit", async (e) => {
  e.preventDefault();
  try {
    const created = await api("/api/parts", {
      method: "POST",
      body: JSON.stringify({
        type: document.getElementById("npType").value,
        partNumber: document.getElementById("npCode").value || null,
        name: document.getElementById("npName").value,
        description: document.getElementById("npDesc").value,
        unitCost: Number(document.getElementById("npCost").value),
        weightKg: Number(document.getElementById("npWeight").value),
        performedBy: "Bhumika Pise"
      })
    });
    e.target.reset();
    toggleNewPart(false);
    showToast(`Created ${created.partNumber} (${created.currentRevision}).`, "success");
    await loadAll();
  } catch (err) {
    showToast(err.message, "error");
  }
});

// Initial load
loadAll();
