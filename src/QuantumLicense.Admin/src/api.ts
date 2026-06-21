import type {
  ApplicationRecord,
  Customer,
  Dashboard,
  GenerateLicenseRequest,
  LicenseDetail,
  LicenseRow,
  Validation
} from "./types";

async function request<T>(url: string, options?: RequestInit): Promise<T> {
  const response = await fetch(url, options);
  if (!response.ok) {
    const message = await response.text();
    throw new Error(message || `Request failed: ${response.status}`);
  }

  return response.json() as Promise<T>;
}

export const api = {
  dashboard: () => request<Dashboard>("/api/licensing/dashboard"),
  applications: () => request<ApplicationRecord[]>("/api/licensing/applications"),
  customers: () => request<Customer[]>("/api/licensing/customers"),
  licenses: () => request<LicenseRow[]>("/api/licensing/licenses"),
  licenseDetail: (id: string) => request<LicenseDetail>(`/api/licensing/licenses/${encodeURIComponent(id)}`),
  validations: () => request<Validation[]>("/api/licensing/validations"),
  issueLicense: (payload: GenerateLicenseRequest) =>
    request<{ license: LicenseRow; document: unknown; fileName: string }>("/api/licensing/licenses", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    }),
  cancelLicense: (id: string, reason: string) =>
    request<{ cancelled: true }>(`/api/licensing/licenses/${encodeURIComponent(id)}/cancel`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ reason })
    }),
  validateLicense: async (file: File) => {
    const form = new FormData();
    form.append("license", file, file.name);
    return request<{ valid: boolean; reason: string; licenseId?: string }>("/api/licensing/validate", {
      method: "POST",
      body: form
    });
  }
};

export function downloadJson(name: string, data: unknown) {
  const blob = new Blob([JSON.stringify(data, null, 2)], { type: "application/json" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}
