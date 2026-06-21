import { useEffect, useMemo, useState } from "react";
import type React from "react";
import {
  Activity,
  AppWindow,
  BadgeCheck,
  Ban,
  Boxes,
  Building2,
  CheckCircle2,
  Copy,
  Download,
  FileKey2,
  KeyRound,
  LayoutDashboard,
  LockKeyhole,
  LogOut,
  Plus,
  RefreshCw,
  Search,
  ShieldCheck,
  UserRound,
  UsersRound,
  XCircle
} from "lucide-react";
import { api, downloadJson } from "./api";
import type {
  ApplicationRecord,
  Customer,
  Dashboard,
  GenerateLicenseRequest,
  LicenseDetail,
  LicenseRow,
  Validation
} from "./types";

type Screen =
  | "dashboard"
  | "applications"
  | "customers"
  | "licenses"
  | "issue"
  | "validations"
  | "security"
  | "portal";

const navItems: Array<{ id: Screen; label: string; icon: typeof LayoutDashboard }> = [
  { id: "dashboard", label: "Dashboard", icon: LayoutDashboard },
  { id: "applications", label: "Aplicaciones", icon: AppWindow },
  { id: "customers", label: "Clientes", icon: UsersRound },
  { id: "licenses", label: "Licencias", icon: FileKey2 },
  { id: "issue", label: "Emitir", icon: Plus },
  { id: "validations", label: "Auditoria", icon: Activity },
  { id: "security", label: "Seguridad", icon: LockKeyhole },
  { id: "portal", label: "Portal cliente", icon: UserRound }
];

const emptyDashboard: Dashboard = {
  applications: 0,
  customers: 0,
  activeLicenses: 0,
  cancelledLicenses: 0,
  expiredLicenses: 0,
  validations24h: 0,
  invalid24h: 0,
  expiringSoon: 0,
  recentValidations: []
};

export function App() {
  const [loggedIn, setLoggedIn] = useState(false);
  const [screen, setScreen] = useState<Screen>("dashboard");
  const [query, setQuery] = useState("");
  const [loading, setLoading] = useState(false);
  const [status, setStatus] = useState("Listo.");
  const [dashboard, setDashboard] = useState<Dashboard>(emptyDashboard);
  const [applications, setApplications] = useState<ApplicationRecord[]>([]);
  const [customers, setCustomers] = useState<Customer[]>([]);
  const [licenses, setLicenses] = useState<LicenseRow[]>([]);
  const [validations, setValidations] = useState<Validation[]>([]);
  const [detail, setDetail] = useState<LicenseDetail | null>(null);

  async function refresh() {
    setLoading(true);
    setStatus("Sincronizando...");
    try {
      const [dashboardData, appsData, customersData, licensesData, validationsData] = await Promise.all([
        api.dashboard(),
        api.applications(),
        api.customers(),
        api.licenses(),
        api.validations()
      ]);
      setDashboard(dashboardData);
      setApplications(appsData);
      setCustomers(customersData);
      setLicenses(licensesData);
      setValidations(validationsData);
      setStatus("Datos actualizados.");
    } catch (error) {
      setStatus(error instanceof Error ? error.message : "No se pudo cargar el panel.");
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    if (loggedIn) {
      refresh();
    }
  }, [loggedIn]);

  if (!loggedIn) {
    return <Login onLogin={() => setLoggedIn(true)} />;
  }

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-mark">
            <ShieldCheck size={20} />
          </div>
          <div>
            <strong>QuantumLicense</strong>
            <span>Back-office PQC</span>
          </div>
        </div>

        <nav className="nav-list">
          {navItems.map((item) => {
            const Icon = item.icon;
            return (
              <button
                className={screen === item.id ? "nav-item active" : "nav-item"}
                key={item.id}
                type="button"
                onClick={() => setScreen(item.id)}
              >
                <Icon size={17} />
                <span>{item.label}</span>
              </button>
            );
          })}
        </nav>

        <div className="sidebar-card">
          <span>Algoritmo</span>
          <strong>ML-DSA-65</strong>
          <small>Firmas postcuanticas para licencias offline y online.</small>
        </div>
      </aside>

      <main className="workspace">
        <header className="topbar">
          <div className="search-box">
            <Search size={16} />
            <input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Buscar licencias, clientes o apps" />
          </div>
          <div className="topbar-actions">
            <Badge tone={loading ? "warning" : "success"}>{status}</Badge>
            <Button variant="outline" onClick={refresh}>
              <RefreshCw size={15} />
              Sync
            </Button>
            <Button variant="ghost" onClick={() => setLoggedIn(false)}>
              <LogOut size={15} />
            </Button>
          </div>
        </header>

        {screen === "dashboard" && (
          <DashboardScreen dashboard={dashboard} licenses={licenses} validations={validations} onOpenLicense={setDetailFromId} />
        )}
        {screen === "applications" && <ApplicationsScreen applications={applications} query={query} />}
        {screen === "customers" && <CustomersScreen customers={customers} query={query} />}
        {screen === "licenses" && (
          <LicensesScreen
            licenses={licenses}
            query={query}
            onOpenLicense={setDetailFromId}
            onCancel={async (id) => {
              await api.cancelLicense(id, "manual_cancel");
              await refresh();
            }}
          />
        )}
        {screen === "issue" && <IssueScreen onIssued={handleIssued} />}
        {screen === "validations" && <ValidationsScreen validations={validations} query={query} />}
        {screen === "security" && <SecurityScreen dashboard={dashboard} />}
        {screen === "portal" && <PortalScreen licenses={licenses} dashboard={dashboard} query={query} />}
      </main>

      {detail && <LicenseDrawer detail={detail} onClose={() => setDetail(null)} />}
    </div>
  );

  async function setDetailFromId(id: string) {
    try {
      setDetail(await api.licenseDetail(id));
    } catch (error) {
      setStatus(error instanceof Error ? error.message : "No se pudo abrir la licencia.");
    }
  }

  async function handleIssued(fileName: string, document: unknown) {
    downloadJson(fileName, document);
    await refresh();
    setScreen("licenses");
    setStatus(`Licencia emitida: ${fileName}`);
  }
}

function Login({ onLogin }: { onLogin: () => void }) {
  return (
    <div className="login-page">
      <section className="login-card">
        <div className="brand large">
          <div className="brand-mark">
            <ShieldCheck size={24} />
          </div>
          <div>
            <strong>QuantumLicense</strong>
            <span>Panel administrativo</span>
          </div>
        </div>
        <div className="login-copy">
          <h1>Licenciamiento postcuantico para software distribuido.</h1>
          <p>Administra aplicaciones, clientes, licencias firmadas, auditoria y validacion offline/online desde un solo panel.</p>
        </div>
        <form
          className="form-grid"
          onSubmit={(event) => {
            event.preventDefault();
            onLogin();
          }}
        >
          <Label title="Email">
            <input defaultValue="admin@quantum.local" type="email" />
          </Label>
          <Label title="Password">
            <input defaultValue="demo" type="password" />
          </Label>
          <Button className="full" type="submit">
            Entrar
          </Button>
        </form>
      </section>
    </div>
  );
}

function DashboardScreen({
  dashboard,
  licenses,
  validations,
  onOpenLicense
}: {
  dashboard: Dashboard;
  licenses: LicenseRow[];
  validations: Validation[];
  onOpenLicense: (id: string) => void;
}) {
  const expiring = licenses.filter((license) => license.status === "active" && daysUntil(license.expiresAt) <= 14).slice(0, 5);
  return (
    <section className="screen">
      <ScreenHeader title="Dashboard" eyebrow="Operacion" description="Control general del sistema de licencias." />
      <div className="metric-grid">
        <Metric title="Activas" value={dashboard.activeLicenses} icon={BadgeCheck} />
        <Metric title="Vencidas" value={dashboard.expiredLicenses} icon={XCircle} />
        <Metric title="Canceladas" value={dashboard.cancelledLicenses} icon={Ban} />
        <Metric title="Validaciones 24h" value={dashboard.validations24h} icon={Activity} />
        <Metric title="Intentos invalidos" value={dashboard.invalid24h} icon={ShieldCheck} />
        <Metric title="Apps" value={dashboard.applications} icon={Boxes} />
      </div>

      <div className="grid-2">
        <Card title="Validaciones recientes" action={<Badge>{validations.length} eventos</Badge>}>
          <DataTable
            columns={["Licencia", "Resultado", "Razon", "Fecha"]}
            rows={validations.slice(0, 7).map((validation) => [
              validation.licenseId || "-",
              <StatusBadge key="result" status={validation.result} />,
              validation.reason,
              formatDate(validation.createdAt)
            ])}
          />
        </Card>
        <Card title="Proximas a vencer" action={<Badge tone="warning">{dashboard.expiringSoon} alertas</Badge>}>
          <div className="stack">
            {expiring.length === 0 && <EmptyState text="No hay licencias en riesgo inmediato." />}
            {expiring.map((license) => (
              <button className="list-row" key={license.id} type="button" onClick={() => onOpenLicense(license.id)}>
                <span>
                  <strong>{license.customer}</strong>
                  <small>{license.application}</small>
                </span>
                <Badge tone="warning">{daysUntil(license.expiresAt)} dias</Badge>
              </button>
            ))}
          </div>
        </Card>
      </div>
    </section>
  );
}

function ApplicationsScreen({ applications, query }: { applications: ApplicationRecord[]; query: string }) {
  const rows = applications.filter((app) => matches(query, app.name, app.code, app.id));
  return (
    <section className="screen">
      <ScreenHeader title="Aplicaciones" eyebrow="Catalogo" description="Apps registradas para emitir licencias." />
      <Card title="Registro de aplicaciones" action={<Badge>{rows.length} apps</Badge>}>
        <DataTable
          columns={["Nombre", "Codigo", "Success URL", "Error URL", "Creada"]}
          rows={rows.map((app) => [app.name, <Code key={app.code}>{app.code}</Code>, app.defaultSuccessUrl, app.defaultErrorUrl, formatDate(app.createdAt)])}
        />
      </Card>
    </section>
  );
}

function CustomersScreen({ customers, query }: { customers: Customer[]; query: string }) {
  const rows = customers.filter((customer) => matches(query, customer.name, customer.email, customer.id));
  return (
    <section className="screen">
      <ScreenHeader title="Clientes" eyebrow="Cuentas" description="Clientes y empresas que reciben licencias." />
      <Card title="Directorio" action={<Badge>{rows.length} clientes</Badge>}>
        <DataTable
          columns={["Cliente", "Email", "Licencias", "Activas", "Vencidas", "Canceladas"]}
          rows={rows.map((customer) => [
            customer.name,
            customer.email,
            customer.licenses,
            customer.activeLicenses,
            customer.expiredLicenses,
            customer.cancelledLicenses
          ])}
        />
      </Card>
    </section>
  );
}

function LicensesScreen({
  licenses,
  query,
  onOpenLicense,
  onCancel
}: {
  licenses: LicenseRow[];
  query: string;
  onOpenLicense: (id: string) => void;
  onCancel: (id: string) => Promise<void>;
}) {
  const rows = licenses.filter((license) => matches(query, license.id, license.application, license.customer, license.customerEmail));
  return (
    <section className="screen">
      <ScreenHeader title="Licencias" eyebrow="Operacion" description="Emision, descarga, validacion y revocacion." />
      <Card title="Registro de licencias" action={<Badge>{rows.length} licencias</Badge>}>
        <DataTable
          columns={["ID", "Aplicacion", "Cliente", "Estado", "Expira", "Acciones"]}
          rows={rows.map((license) => [
            <Code key={license.id}>{shortId(license.id)}</Code>,
            license.application,
            <>
              <strong>{license.customer}</strong>
              <small>{license.customerEmail}</small>
            </>,
            <StatusBadge key="status" status={license.status} />,
            formatDate(license.expiresAt),
            <div className="row-actions" key="actions">
              <Button size="sm" variant="outline" onClick={() => onOpenLicense(license.id)}>
                Ver
              </Button>
              <a className="button sm ghost" href={`/api/licensing/licenses/${encodeURIComponent(license.id)}/file`}>
                <Download size={14} />
              </a>
              <Button size="sm" variant="destructive" onClick={() => onCancel(license.id)}>
                Cancelar
              </Button>
            </div>
          ])}
        />
      </Card>
    </section>
  );
}

function IssueScreen({ onIssued }: { onIssued: (fileName: string, document: unknown) => Promise<void> }) {
  const [features, setFeatures] = useState("pro,offline,exports");
  const [busy, setBusy] = useState(false);
  const defaultDate = useMemo(() => {
    const date = new Date();
    date.setFullYear(date.getFullYear() + 1);
    return date.toISOString().slice(0, 10);
  }, []);

  return (
    <section className="screen">
      <ScreenHeader title="Crear licencia" eyebrow="Emision" description="Genera un archivo .lic firmado con ML-DSA." />
      <Card title="Nueva licencia" action={<Badge tone="success">ML-DSA-65</Badge>}>
        <form className="issue-form" onSubmit={submit}>
          <div className="form-grid two">
            <Label title="App code">
              <input name="applicationCode" defaultValue="sample-app" required />
            </Label>
            <Label title="App name">
              <input name="applicationName" defaultValue="Sample App" required />
            </Label>
            <Label title="Cliente">
              <input name="customerName" defaultValue="Cliente Demo" required />
            </Label>
            <Label title="Email">
              <input name="customerEmail" defaultValue="cliente@example.com" type="email" required />
            </Label>
            <Label title="Expira">
              <input name="expiresAt" defaultValue={defaultDate} type="date" required />
            </Label>
            <Label title="Tipo">
              <select name="licenseType" defaultValue="hybrid">
                <option value="offline">Offline</option>
                <option value="online">Online</option>
                <option value="hybrid">Hibrida</option>
              </select>
            </Label>
          </div>
          <Label title="Hardware hash">
            <input name="hardwareHash" placeholder="Opcional" />
          </Label>
          <Label title="Features">
            <input value={features} onChange={(event) => setFeatures(event.target.value)} />
          </Label>
          <div className="form-grid two">
            <Label title="Success URL">
              <input name="successUrl" defaultValue="https://example.com/access?license={license_id}" />
            </Label>
            <Label title="Error URL">
              <input name="errorUrl" defaultValue="https://example.com/license-error?reason={reason}" />
            </Label>
          </div>
          <div className="form-footer">
            <p>La fecha, features, hardware hash y URLs quedan dentro del payload firmado.</p>
            <Button disabled={busy} type="submit">
              <FileKey2 size={16} />
              Emitir .lic
            </Button>
          </div>
        </form>
      </Card>
    </section>
  );

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    const form = new FormData(event.currentTarget);
    const payload: GenerateLicenseRequest = {
      applicationCode: String(form.get("applicationCode") || ""),
      applicationName: String(form.get("applicationName") || ""),
      customerName: String(form.get("customerName") || ""),
      customerEmail: String(form.get("customerEmail") || ""),
      expiresAt: new Date(`${form.get("expiresAt")}T23:59:59Z`).toISOString(),
      licenseType: String(form.get("licenseType") || "hybrid"),
      hardwareHash: String(form.get("hardwareHash") || "").trim() || null,
      features: features.split(",").map((feature) => feature.trim()).filter(Boolean),
      limits: {},
      claims: {},
      successUrl: String(form.get("successUrl") || ""),
      errorUrl: String(form.get("errorUrl") || "")
    };

    const result = await api.issueLicense(payload);
    await onIssued(result.fileName, result.document);
    setBusy(false);
  }
}

function ValidationsScreen({ validations, query }: { validations: Validation[]; query: string }) {
  const rows = validations.filter((validation) => matches(query, validation.licenseId, validation.reason, validation.hardwareHash, validation.customerEmail));
  return (
    <section className="screen">
      <ScreenHeader title="Validaciones" eyebrow="Auditoria" description="Intentos de validacion online registrados por la API." />
      <Card title="Eventos" action={<Badge>{rows.length} registros</Badge>}>
        <DataTable
          columns={["Fecha", "Licencia", "Aplicacion", "Cliente", "Resultado", "Razon", "Hardware"]}
          rows={rows.map((validation) => [
            formatDate(validation.createdAt),
            <Code key={validation.licenseId}>{shortId(validation.licenseId)}</Code>,
            validation.application || validation.applicationId,
            validation.customer || "-",
            <StatusBadge key="result" status={validation.result} />,
            validation.reason,
            validation.hardwareHash ? shortId(validation.hardwareHash) : "-"
          ])}
        />
      </Card>
    </section>
  );
}

function SecurityScreen({ dashboard }: { dashboard: Dashboard }) {
  const publicKey = dashboard.publicKey || "";
  return (
    <section className="screen">
      <ScreenHeader title="Seguridad" eyebrow="Criptografia" description="Llaves, algoritmo y riesgos operativos." />
      <div className="grid-2">
        <Card title="Clave publica">
          <div className="key-box">
            <KeyRound size={20} />
            <code>{publicKey || "Genera el primer dashboard para crear la llave maestra."}</code>
          </div>
          <Button variant="outline" onClick={() => navigator.clipboard.writeText(publicKey)} disabled={!publicKey}>
            <Copy size={15} />
            Copiar clave publica
          </Button>
        </Card>
        <Card title="Estado de clave privada">
          <div className="risk-list">
            <Risk ok title="Firma PQC" detail="ML-DSA-65 activo para nuevas licencias." />
            <Risk title="Key vault pendiente" detail="La version actual usa store JSON local. Produccion debe usar Key Vault, HSM o DPAPI." />
            <Risk title="Revocacion offline" detail="Una licencia cancelada requiere validacion online periodica para detectarse en apps offline." />
          </div>
        </Card>
      </div>
    </section>
  );
}

function PortalScreen({ licenses, dashboard, query }: { licenses: LicenseRow[]; dashboard: Dashboard; query: string }) {
  const rows = licenses.filter((license) => matches(query, license.customer, license.customerEmail, license.id)).slice(0, 8);
  return (
    <section className="screen">
      <ScreenHeader title="Portal cliente" eyebrow="Vista limitada" description="Mock funcional de la pantalla que veria un cliente final." />
      <div className="portal-shell">
        <Card title="Mis licencias" action={<Badge>{rows.length}</Badge>}>
          <div className="stack">
            {rows.length === 0 && <EmptyState text="Cuando existan licencias, apareceran aqui." />}
            {rows.map((license) => (
              <div className="portal-license" key={license.id}>
                <div>
                  <strong>{license.application}</strong>
                  <small>{license.id}</small>
                </div>
                <StatusBadge status={license.status} />
                <a className="button sm outline" href={`/api/licensing/licenses/${encodeURIComponent(license.id)}/file`}>
                  Descargar .lic
                </a>
              </div>
            ))}
          </div>
        </Card>
        <Card title="Soporte">
          <p className="muted">El cliente final podria solicitar reset de hardware, renovacion o soporte. No ve llaves privadas ni otros clientes.</p>
          <Badge tone="success">{dashboard.publicKey ? "Clave publica disponible" : "Esperando clave"}</Badge>
        </Card>
      </div>
    </section>
  );
}

function LicenseDrawer({ detail, onClose }: { detail: LicenseDetail; onClose: () => void }) {
  return (
    <aside className="drawer">
      <div className="drawer-card">
        <div className="drawer-header">
          <div>
            <p>Detalle de licencia</p>
            <h2>{shortId(detail.id)}</h2>
          </div>
          <Button variant="ghost" onClick={onClose}>
            <XCircle size={18} />
          </Button>
        </div>
        <div className="drawer-grid">
          <Info label="Estado" value={<StatusBadge status={detail.status} />} />
          <Info label="Algoritmo" value={detail.algorithm} />
          <Info label="Expira" value={formatDate(detail.expiresAt)} />
          <Info label="Cliente" value={detail.customer?.name || detail.customerEmail || "-"} />
        </div>
        <Card title="Payload firmado">
          <pre className="json-box">{JSON.stringify(detail.payload, null, 2)}</pre>
        </Card>
        <Card title="Firma">
          <code className="signature">{detail.signature}</code>
        </Card>
      </div>
    </aside>
  );
}

function ScreenHeader({ eyebrow, title, description }: { eyebrow: string; title: string; description: string }) {
  return (
    <div className="screen-header">
      <div>
        <p>{eyebrow}</p>
        <h1>{title}</h1>
      </div>
      <span>{description}</span>
    </div>
  );
}

function Card({ title, action, children }: { title: string; action?: React.ReactNode; children: React.ReactNode }) {
  return (
    <section className="card">
      <div className="card-header">
        <h2>{title}</h2>
        {action}
      </div>
      {children}
    </section>
  );
}

function Metric({ title, value, icon: Icon }: { title: string; value: number; icon: typeof LayoutDashboard }) {
  return (
    <article className="metric">
      <div>
        <span>{title}</span>
        <strong>{value}</strong>
      </div>
      <Icon size={18} />
    </article>
  );
}

function DataTable({ columns, rows }: { columns: string[]; rows: React.ReactNode[][] }) {
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>{columns.map((column) => <th key={column}>{column}</th>)}</tr>
        </thead>
        <tbody>
          {rows.length === 0 && (
            <tr>
              <td colSpan={columns.length}>Sin datos.</td>
            </tr>
          )}
          {rows.map((row, rowIndex) => (
            <tr key={rowIndex}>
              {row.map((cell, cellIndex) => (
                <td key={cellIndex}>{cell}</td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Button({
  children,
  className = "",
  variant = "default",
  size = "md",
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement> & { variant?: "default" | "outline" | "ghost" | "destructive"; size?: "md" | "sm" }) {
  return (
    <button className={`button ${variant} ${size} ${className}`} type="button" {...props}>
      {children}
    </button>
  );
}

function Badge({ children, tone = "neutral" }: { children: React.ReactNode; tone?: "neutral" | "success" | "warning" | "danger" }) {
  return <span className={`badge ${tone}`}>{children}</span>;
}

function StatusBadge({ status }: { status: string }) {
  const normalized = status?.toLowerCase() || "unknown";
  const tone =
    normalized === "valid" || normalized === "active"
      ? "success"
      : normalized.includes("cancel") || normalized.includes("invalid") || normalized.includes("bad") || normalized.includes("expired")
        ? "danger"
        : "warning";
  return <Badge tone={tone}>{status || "unknown"}</Badge>;
}

function Label({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <label className="field">
      <span>{title}</span>
      {children}
    </label>
  );
}

function Info({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <div className="info">
      <span>{label}</span>
      <strong>{value}</strong>
    </div>
  );
}

function Risk({ ok, title, detail }: { ok?: boolean; title: string; detail: string }) {
  return (
    <div className="risk">
      {ok ? <CheckCircle2 size={17} /> : <XCircle size={17} />}
      <span>
        <strong>{title}</strong>
        <small>{detail}</small>
      </span>
    </div>
  );
}

function Code({ children }: { children: React.ReactNode }) {
  return <code className="inline-code">{children}</code>;
}

function EmptyState({ text }: { text: string }) {
  return <p className="empty-state">{text}</p>;
}

function matches(query: string, ...values: Array<string | undefined>) {
  if (!query.trim()) {
    return true;
  }

  const normalized = query.trim().toLowerCase();
  return values.some((value) => value?.toLowerCase().includes(normalized));
}

function formatDate(value?: string) {
  if (!value) {
    return "-";
  }

  return new Intl.DateTimeFormat("es", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit"
  }).format(new Date(value));
}

function shortId(value?: string) {
  if (!value) {
    return "-";
  }

  return value.length > 14 ? `${value.slice(0, 10)}...` : value;
}

function daysUntil(value: string) {
  const diff = new Date(value).getTime() - Date.now();
  return Math.max(0, Math.ceil(diff / 86_400_000));
}
