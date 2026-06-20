const elements = {
  refreshButton: document.querySelector("#refreshButton"),
  activeLicenses: document.querySelector("#activeLicenses"),
  cancelledLicenses: document.querySelector("#cancelledLicenses"),
  expiredLicenses: document.querySelector("#expiredLicenses"),
  validations24h: document.querySelector("#validations24h"),
  publicKeyPreview: document.querySelector("#publicKeyPreview"),
  officeStatus: document.querySelector("#officeStatus"),
  licenseRows: document.querySelector("#licenseRows"),
  licenseForm: document.querySelector("#licenseForm"),
  validateButton: document.querySelector("#validateButton"),
  validateInput: document.querySelector("#validateInput")
};

elements.refreshButton.addEventListener("click", loadOffice);
elements.licenseForm.addEventListener("submit", issueLicense);
elements.validateButton.addEventListener("click", () => elements.validateInput.click());
elements.validateInput.addEventListener("change", validateLicenseFile);

setDefaultDate();
loadOffice();

function setDefaultDate() {
  const date = new Date();
  date.setFullYear(date.getFullYear() + 1);
  elements.licenseForm.elements.expiresAt.value = date.toISOString().slice(0, 10);
}

async function loadOffice() {
  setStatus("Sincronizando...");
  const [dashboard, licenses] = await Promise.all([
    fetchJson("/api/licensing/dashboard"),
    fetchJson("/api/licensing/licenses")
  ]);

  elements.activeLicenses.textContent = dashboard.activeLicenses ?? 0;
  elements.cancelledLicenses.textContent = dashboard.cancelledLicenses ?? 0;
  elements.expiredLicenses.textContent = dashboard.expiredLicenses ?? 0;
  elements.validations24h.textContent = dashboard.validations24h ?? 0;
  elements.publicKeyPreview.textContent = dashboard.publicKey ? `${dashboard.publicKey.slice(0, 52)}...` : "...";
  renderLicenses(licenses);
  setStatus("Listo.");
}

function renderLicenses(licenses) {
  elements.licenseRows.innerHTML = "";
  if (!licenses.length) {
    elements.licenseRows.innerHTML = `<tr><td colspan="6">Sin licencias aun.</td></tr>`;
    return;
  }

  licenses.forEach((license) => {
    const row = document.createElement("tr");
    row.innerHTML = `
      <td><code>${escapeHtml(shortId(license.id))}</code></td>
      <td>${escapeHtml(license.application)}</td>
      <td>${escapeHtml(license.customer)}<br><small>${escapeHtml(license.customerEmail)}</small></td>
      <td><span class="pill ${escapeHtml(license.status)}">${escapeHtml(license.status)}</span></td>
      <td>${formatDate(license.expiresAt)}</td>
      <td>
        <div class="table-actions">
          <a href="/api/licensing/licenses/${encodeURIComponent(license.id)}/file">.lic</a>
          <a href="/api/licensing/redirect/${encodeURIComponent(license.id)}" target="_blank" rel="noreferrer">go</a>
          <button type="button" data-cancel="${escapeHtml(license.id)}">x</button>
        </div>
      </td>
    `;
    row.querySelector("[data-cancel]")?.addEventListener("click", () => cancelLicense(license.id));
    elements.licenseRows.appendChild(row);
  });
}

async function issueLicense(event) {
  event.preventDefault();
  const form = new FormData(elements.licenseForm);
  const request = {
    applicationCode: String(form.get("applicationCode") || ""),
    applicationName: String(form.get("applicationName") || ""),
    customerName: String(form.get("customerName") || ""),
    customerEmail: String(form.get("customerEmail") || ""),
    expiresAt: new Date(`${form.get("expiresAt")}T23:59:59Z`).toISOString(),
    licenseType: "standard",
    hardwareHash: String(form.get("hardwareHash") || "").trim() || null,
    features: String(form.get("features") || "").split(",").map((item) => item.trim()).filter(Boolean),
    limits: {},
    claims: {},
    successUrl: String(form.get("successUrl") || ""),
    errorUrl: String(form.get("errorUrl") || "")
  };

  setStatus("Emitiendo licencia...");
  const result = await fetchJson("/api/licensing/licenses", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(request)
  });

  downloadFile(result.fileName, JSON.stringify(result.document, null, 2), "application/json");
  setStatus(`Emitida: ${result.license.id}`);
  await loadOffice();
}

async function validateLicenseFile(event) {
  const file = event.target.files?.[0];
  if (!file) {
    return;
  }

  const form = new FormData();
  form.append("license", file, file.name);
  setStatus("Validando licencia...");
  const result = await fetchJson("/api/licensing/validate", {
    method: "POST",
    body: form
  });
  setStatus(result.valid ? `Valida: ${result.licenseId}` : `Invalida: ${result.reason}`);
  elements.validateInput.value = "";
  await loadOffice();
}

async function cancelLicense(licenseId) {
  setStatus("Cancelando...");
  await fetchJson(`/api/licensing/licenses/${encodeURIComponent(licenseId)}/cancel`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ reason: "manual_cancel" })
  });
  await loadOffice();
}

async function fetchJson(url, options) {
  const response = await fetch(url, options);
  if (!response.ok) {
    const text = await response.text();
    throw new Error(text || `HTTP ${response.status}`);
  }
  return response.json();
}

function downloadFile(fileName, content, type) {
  const blob = new Blob([content], { type });
  const link = document.createElement("a");
  link.href = URL.createObjectURL(blob);
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(link.href);
}

function setStatus(message) {
  elements.officeStatus.textContent = message;
}

function shortId(id) {
  return id.length > 18 ? `${id.slice(0, 10)}...${id.slice(-4)}` : id;
}

function formatDate(value) {
  return new Date(value).toLocaleDateString("es", { year: "numeric", month: "short", day: "2-digit" });
}

function escapeHtml(value) {
  return String(value ?? "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}
