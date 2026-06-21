export type Dashboard = {
  publicKey?: string;
  applications: number;
  customers: number;
  activeLicenses: number;
  cancelledLicenses: number;
  expiredLicenses: number;
  validations24h: number;
  invalid24h: number;
  expiringSoon: number;
  recentValidations: Validation[];
};

export type ApplicationRecord = {
  id: string;
  code: string;
  name: string;
  defaultSuccessUrl: string;
  defaultErrorUrl: string;
  createdAt: string;
};

export type Customer = {
  id: string;
  name: string;
  email: string;
  createdAt: string;
  licenses: number;
  activeLicenses: number;
  expiredLicenses: number;
  cancelledLicenses: number;
};

export type LicenseRow = {
  id: string;
  status: string;
  statusReason?: string;
  issuedAt: string;
  expiresAt: string;
  application: string;
  applicationCode: string;
  customer: string;
  customerEmail: string;
};

export type Validation = {
  id: string;
  licenseId: string;
  applicationId: string;
  application?: string;
  customer?: string;
  customerEmail?: string;
  result: string;
  reason: string;
  hardwareHash: string;
  createdAt: string;
};

export type LicenseDetail = LicenseRow & {
  algorithm: string;
  signature: string;
  payload: Record<string, unknown>;
  application?: ApplicationRecord;
  customer?: Customer;
  validations: Validation[];
};

export type GenerateLicenseRequest = {
  applicationCode: string;
  applicationName: string;
  customerName: string;
  customerEmail: string;
  expiresAt: string;
  licenseType: string;
  hardwareHash: string | null;
  features: string[];
  limits: Record<string, unknown>;
  claims: Record<string, unknown>;
  successUrl: string;
  errorUrl: string;
};
