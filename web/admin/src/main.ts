import { Component, ChangeDetectorRef, inject } from "@angular/core";
import { bootstrapApplication } from "@angular/platform-browser";
import {
  provideRouter,
  Router,
  RouterOutlet,
  RouterLink,
  NavigationEnd,
} from "@angular/router";
import {
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from "@angular/forms";
import { KeyValuePipe } from "@angular/common";
import { Overview } from "./overview";
import { Api, Fields, Intent } from "./api";
import { operations } from "./operations";
import { names, groups, labels } from "./labels";
@Component({ selector: "lf-anchor", template: "" })
class Anchor {}
@Component({
  selector: "lf-root",
  imports: [
    Overview,
    RouterOutlet,
    RouterLink,
    ReactiveFormsModule,
    KeyValuePipe,
  ],
  templateUrl: "./main.html",
})
class Admin {
  api = inject(Api);
  router = inject(Router);
  cd = inject(ChangeDetectorRef);
  me: any;
  permissions = new Set<string>();
  names = names;
  groups = groups;
  labels = labels;
  menu: Record<string, string[]> = {};
  op = "Login";
  error = "";
  busy = false;
  info = "";
  challenge = "";
  filter = "";
  query = "";
  get matches() {
    return [...this.permissions].filter((n) =>
      (names[n] || n).includes(this.query.trim()),
    );
  }
  form = new FormGroup<Record<string, FormControl<string>>>({});
  fields: string[] = [];
  results: Record<string, any>[] = [];
  wallets: any[] = [];
  cursor = "";
  history = [""];
  preview: any;
  tag = "";
  retry?: Intent;
  abort = new AbortController();
  ready = false;
  dates = ["from", "to", "asOf", "expiresAt", "cutoff"];
  arrays = ["roleIds", "permissionIds", "rows"];
  choices: { id: string; name: string }[] = [];
  async loadChoices(name: string, signal: AbortSignal, role?: string) {
    this.busy = true;
    try {
      let cursor = "";
      const choices = [];
      do {
        const { data } = await this.api.send(
          name,
          { limit: "100", cursor },
          "",
          signal,
        );
        if (signal.aborted) return;
        for (const item of data.items)
          if (item.family !== "SuperAdmin")
            choices.push({ id: item.id, name: item.name ?? item.code });
        cursor = data.nextCursor;
      } while (cursor);
      this.choices = choices;
      const current = choices.find((c) => c.name === role);
      if (current)
        this.form.controls["roleIds"].setValue(JSON.stringify([current.id]));
    } catch (e) {
      if (!signal.aborted) this.fail(e);
    } finally {
      if (!signal.aborted) this.busy = false;
      this.cd.markForCheck();
    }
  }
  selected(k: string): string[] {
    return JSON.parse(this.form.controls[k].value || "[]");
  }
  choose(k: string, select: HTMLSelectElement) {
    this.form.controls[k].setValue(
      JSON.stringify(
        Array.from(select.selectedOptions, (o) => o.value).filter(Boolean),
      ),
    );
  }
  get current() {
    return operations.find((o) => o.name === this.op);
  }
  get storage() {
    return "ledgerflow:" + this.me?.id;
  }
  get unified() {
    return (
      this.me?.roles?.includes("SuperAdmin") === true &&
      this.permissions.has("Summary")
    );
  }
  currency = "IRR";
  period = 7;
  readonly shortcuts = [
    ["ListUsers", "مدیریت مشتریان"],
    ["WalletReport", "مدیریت کیف پول‌ها"],
    ["ListAccounts", "حساب‌ها و دفتر کل"],
    ["ListDeposits", "واریز"],
    ["ListWithdrawals", "برداشت"],
    ["CreateTransfer", "انتقال وجه"],
    ["ListTransactions", "تراکنش‌ها"],
    ["ListSettlements", "تسویه‌حساب"],
    ["ListRuns", "مغایرت‌گیری"],
    ["Summary", "گزارش‌های مالی"],
    ["RiskCenter", "کنترل ریسک و تقلب"],
    ["ListAudit", "حسابرسی"],
    ["ListSessions", "امنیت نشست‌ها"],
    ["ListRoles", "نقش‌ها و دسترسی‌ها"],
    ["Settings", "تنظیمات سیستم"],
  ];
  savePreferences(currency: string, days: string) {
    this.currency = currency === "USD" ? "USD" : "IRR";
    this.period = days === "30" ? 30 : days === "1" ? 1 : 7;
    localStorage.setItem(
      this.storage + ":display",
      this.currency + "/" + this.period,
    );
    this.info = "تنظیمات این حساب در مرورگر ذخیره شد";
  }
  readonly columns: Record<string, string[]> = {
    ListUsers: ["email", "status", "roles", "mfaEnabled", "createdAt"],
    ListRoles: ["name", "family", "isSystem", "createdAt"],
    ListPermissions: ["code", "family"],
    ListSettlements: ["currency", "netMinor", "status", "itemCount", "cutoff"],
    ListTransactions: [
      "type",
      "amountMinor",
      "currency",
      "status",
      "createdAt",
    ],
    TransactionReport: [
      "type",
      "amountMinor",
      "currency",
      "status",
      "reference",
      "createdAt",
    ],
    WalletReport: [
      "walletId",
      "currency",
      "postedMinor",
      "heldMinor",
      "availableMinor",
    ],
    DifferenceReport: ["kind", "status", "createdAt"],
    SettlementReport: ["currency", "netMinor", "status", "itemCount", "cutoff"],
    ListAudit: ["action", "outcome", "at", "traceId"],
  };
  statusFilter = "";
  get statuses(): string[] {
    return [
      ...new Set<string>(this.results.map((r) => r["status"]).filter(Boolean)),
    ];
  }
  get visible() {
    return this.results.filter(
      (r) =>
        (!this.statusFilter || r["status"] === this.statusFilter) &&
        JSON.stringify(r).toLowerCase().includes(this.filter.toLowerCase()),
    );
  }
  constructor() {
    this.router.events.subscribe((e) => {
      if (e instanceof NavigationEnd && this.ready) this.route();
    });
    this.start();
  }
  async start() {
    this.busy = true;
    try {
      if (document.cookie.includes("csrf=")) {
        await this.api.send("Refresh");
        await this.loadUser();
      }
    } catch {
      this.api.token = "";
    }
    this.ready = true;
    this.busy = false;
    this.route();
  }
  async loadUser() {
    this.me = (await this.api.send("GetMe")).data;
    this.permissions = new Set(
      (await this.api.send("MyPermissions", { limit: "100" })).data.items.map(
        (p: any) => p.code,
      ),
    );
    this.menu = {};
    const [currency, period] = (
      localStorage.getItem(this.storage + ":display") || ""
    ).split("/");
    this.currency = currency === "USD" ? "USD" : "IRR";
    this.period = period === "30" ? 30 : period === "1" ? 1 : 7;
    if (this.unified) {
      this.menu["Oversight"] = [
        "RiskCenter",
        "WalletReport",
        "SetLimits",
        "PlaceHold",
        "ReleaseHold",
        "FreezeWallet",
        "UnfreezeWallet",
      ];
      this.menu["System"] = ["Settings", "ListCurrencies", "ListSessions"];
    }
    for (const o of operations)
      if (
        this.permissions.has(o.name) &&
        !this.menu["Oversight"]?.includes(o.name) &&
        !this.menu["System"]?.includes(o.name)
      )
        (this.menu[o.controller] ??= []).push(o.name);
    this.retry = JSON.parse(sessionStorage.getItem(this.storage) || "null");
  }
  route() {
    const name = this.router.url.slice(1).split("?")[0];
    this.open(
      this.me
        ? this.permissions.has(name) ||
          (this.unified && ["RiskCenter", "Settings"].includes(name))
          ? name
          : "Dashboard"
        : name === "Register"
          ? "Register"
          : "Login",
    );
  }
  reviewRow: any;
  open(name: string, preset: Fields = {}) {
    this.reviewRow = null;
    this.abort.abort();
    this.abort = new AbortController();
    this.op = name;
    this.choices = [];
    if (name !== "VerifyLogin") this.challenge = "";
    this.form = new FormGroup<Record<string, FormControl<string>>>({});
    this.results = [];
    this.error = this.info = this.cursor = this.filter = this.tag = "";
    this.history = [""];
    this.busy = false;
    this.preview = null;
    const o = this.current;
    this.fields = o
      ? [
          ...Array.from(o.path.matchAll(/\{(\w+)\}/g), (m) => m[1]),
          ...o.fields,
        ].filter((k) => !["reference", "challengeId"].includes(k))
      : [];
    if (o?.verb === "PUT" || name === "DeleteRole") this.fields.push("etag");
    const required = this.fields.length;
    if (name === "ListTransactions")
      this.fields.push(
        "type",
        "status",
        "walletId",
        "currency",
        "reference",
        "from",
        "to",
      );
    const report =
      this.unified &&
      [
        "Summary",
        "WalletReport",
        "TransactionReport",
        "SettlementReport",
        "DifferenceReport",
        "TrialBalance",
        "ListAudit",
        "ExportTransactions",
      ].includes(name);
    if (report) {
      const end = Date.now();
      const local = (ms: number) =>
        new Date(ms - new Date(ms).getTimezoneOffset() * 60000)
          .toISOString()
          .slice(0, 19);
      const start =
        Math.floor((end + 12600000) / 86400000) * 86400000 -
        12600000 -
        (this.period - 1) * 86400000;
      preset = {
        currency: this.currency,
        from: local(start),
        to: local(end),
        asOf: local(end),
        ...preset,
      };
    }
    this.fields.forEach((f, i) => {
      const validators =
        i < required && !(name === "SetLimits" && f === "etag")
          ? [Validators.required]
          : [];
      if (f.endsWith("Minor"))
        validators.push(Validators.pattern(/^[1-9][0-9]{0,12}$/));
      if (f === "code" && ["EnableMfa", "VerifyLogin"].includes(name))
        validators.push(Validators.pattern(/^[0-9۰-۹٠-٩]{6}$/));
      if (f === "reason") validators.push(Validators.minLength(5));
      if (f === "email") validators.push(Validators.email);
      if (f === "password") validators.push(Validators.minLength(12));
      this.form.addControl(
        f,
        new FormControl(
          preset[f] ?? (f === "currency" && i < required ? "IRR" : ""),
          { nonNullable: true, validators },
        ),
      );
    });
    this.form.valueChanges.subscribe(() => (this.preview = null));
    if (name === "SetUserRoles" && this.permissions.has("ListRoles"))
      this.loadChoices("ListRoles", this.abort.signal, preset["role"]);
    else if (
      name === "SetRolePermissions" &&
      this.permissions.has("ListPermissions")
    )
      this.loadChoices("ListPermissions", this.abort.signal);
    else if (name === "Dashboard") this.dashboard();
    else if (o?.verb === "GET" && (!required || report)) this.submit();
    this.cd.markForCheck();
  }
  async dashboard() {
    this.wallets = [];
    const signal = this.abort.signal;
    if (this.retry?.location) {
      await this.poll(this.retry, signal);
      return;
    }
    if (!this.permissions.has("ListWallets")) return;
    this.busy = true;
    try {
      const items = (await this.api.send("ListWallets", {}, "", signal)).data
        .items;
      this.wallets = await Promise.all(
        items.map(async (w: any) => ({
          ...w,
          ...(await this.api.send("GetBalance", { id: w.id }, "", signal)).data,
        })),
      );
    } catch (e) {
      if (!signal.aborted) this.fail(e);
    } finally {
      if (!signal.aborted) this.busy = false;
      this.cd.markForCheck();
    }
  }
  actions(row: any): string[] {
    const map: Record<string, string[]> = {
      ListUsers: ["GetUser"],
      GetUser:
        row.id === this.me?.id || row.roles?.includes("SuperAdmin")
          ? []
          : ["SetUserStatus", "SetUserRoles"],
      WalletReport:
        this.unified && row.status !== "Closed"
          ? [
              row.status === "Frozen" ? "UnfreezeWallet" : "FreezeWallet",
              "SetLimits",
              "PlaceHold",
            ]
          : [],
      DifferenceReport: row.status === "Open" ? ["ResolveDifference"] : [],
      ListRoles: ["GetRole"],
      GetRole: row.isSystem ? [] : ["SetRolePermissions", "DeleteRole"],
      ListPermissions: ["GetPermission"],
      ListWallets: [
        "GetBalance",
        "GetLimits",
        "ListHolds",
        "CreateDeposit",
        "CreateWithdrawal",
        "CreateTransfer",
      ],
      ListDeposits: ["GetDeposit"],
      ListWithdrawals: ["GetWithdrawal"],
      GetWithdrawal: row.status === "Pending" ? ["CancelWithdrawal"] : [],
      ListTransactions: ["GetTransaction"],
      ListTransfers: ["GetTransfer"],
      GetTransfer: ["RefundTransfer", "ListRefunds"],
      GetTransaction:
        row.type === "Transfer" ? ["RefundTransfer", "ListRefunds"] : [],
      ListAccounts: ["ListAccountLines"],
      ListEntries: ["GetEntry"],
      ListSettlements: ["GetSettlement", "ListSettlementItems"],
      GetSettlement:
        row.status === "Draft"
          ? row.createdBy === this.me?.id
            ? []
            : ["ApproveSettlement"]
          : row.status === "Approved"
            ? ["ExecuteSettlement"]
            : row.status === "Failed"
              ? ["RetrySettlement"]
              : [],
      ListRuns: ["GetRun", "ListDiscrepancies"],
      GetRun:
        row.status === "Imported" || row.status === "Failed"
          ? ["MatchStatement"]
          : ["ListDiscrepancies"],
      ListDiscrepancies: row.status === "Open" ? ["ResolveDifference"] : [],
      ListAudit: ["GetAudit", "TraceAudit"],
      ListSessions: ["RevokeSession"],
    };
    return (map[this.op] ?? []).filter((n) => this.permissions.has(n));
  }
  follow(name: string, row: any) {
    const preset = {
      id: row.id,
      walletId: row.id,
      sourceWalletId: row.id,
      traceId: row.traceId ?? "",
      providerRef: row.providerRef ?? "",
      currency: row.currency ?? "IRR",
      etag: this.tag,
      role: row.roles?.[0] ?? "",
      permissionIds: JSON.stringify(row.permissionIds ?? []),
    };
    this.open(name, preset);
    if (
      ["SimulateDeposit", "SimulateWithdrawal", "ResolveDifference"].includes(
        name,
      )
    )
      this.reviewRow = row;
    if (this.current?.verb === "GET" && this.fields.length) this.submit();
  }
  options(k: string): string[] {
    if (k === "currency") return ["IRR", "USD"];
    if (k === "outcome") return ["Success", "Failed", "Timeout"];
    if (k === "status" && this.op === "SetUserStatus")
      return ["Active", "Disabled"];
    return [];
  }
  table(value: unknown): Record<string, any>[] | null {
    return Array.isArray(value) &&
      value.length &&
      value.every((x) => x && typeof x === "object")
      ? value
      : null;
  }
  keys = Object.keys;
  display(value: any): string {
    if (typeof value === "boolean") return value ? "بله" : "خیر";
    if (value === null) return "—";
    if (Array.isArray(value) && value.every((v) => typeof v === "string"))
      return value.join("، ") || "—";
    if (typeof value === "object") return JSON.stringify(value, null, 2);
    if (typeof value === "string" && /^\d{4}-\d\d-\d\dT.*Z$/.test(value))
      return new Date(value).toLocaleString("fa-IR", {
        timeZone: "Asia/Tehran",
      });
    return labels[value] ?? String(value);
  }
  fail(e: any) {
    if (e?.status === 401 && this.me) {
      this.api.token = "";
      this.permissions.clear();
      this.me = null;
      this.retry = undefined;
      this.open("Login");
    }
    const errors: Fields = {
      UNAUTHENTICATED: "اطلاعات ورود یا نشست معتبر نیست",
      FORBIDDEN: "مجوز این عملیات را ندارید",
      INSUFFICIENT_FUNDS: "موجودی قابل استفاده کافی نیست",
      LIMIT_EXCEEDED: "سقف مجاز رد شده است",
      INVALID_STATE: "وضعیت فعلی اجازه این عملیات را نمی‌دهد",
      INVALID_AMOUNT: "مبلغ معتبر نیست",
      NOT_FOUND: "موردی پیدا نشد",
      CURRENCY_MISMATCH: "ارزها یکسان نیستند",
      INVALID_REQUEST: "ورودی‌ها را بررسی کنید",
      REFERENCE_EXISTS: "کد پیگیری تکراری است",
      PRECONDITION_FAILED: "نسخه قدیمی است. اطلاعات را دوباره بخوانید",
      RATE_LIMITED: "تعداد درخواست‌ها زیاد است. کمی صبر کنید",
    };
    this.error =
      errors[e?.code] ??
      (e instanceof SyntaxError
        ? "ساختار JSON را بررسی کنید"
        : "نتیجه هنوز مشخص نیست");
  }
  save(intent?: Intent) {
    this.retry = intent;
    if (intent) sessionStorage.setItem(this.storage, JSON.stringify(intent));
    else sessionStorage.removeItem(this.storage);
  }
  async submit(saved?: Intent, page = false) {
    if (this.busy) return;
    if (saved?.location) {
      this.busy = true;
      await this.poll(saved, this.abort.signal);
      this.busy = false;
      this.cd.markForCheck();
      return;
    }
    if (!saved && this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const name = saved?.name ?? this.op;
    const signal = this.abort.signal;
    this.busy = true;
    this.error = this.info = "";
    this.results = [];
    try {
      const fields = saved?.fields ?? this.form.getRawValue();
      if (!saved) {
        for (const k of this.dates)
          if (fields[k]) fields[k] = new Date(fields[k]).toISOString();
        if (["VerifyLogin", "EnableMfa"].includes(name))
          fields["code"] = fields["code"].replace(/[۰-۹٠-٩]/g, (d) =>
            String(d.charCodeAt(0) & 15),
          );
        if (name === "VerifyLogin") fields["challengeId"] = this.challenge;
        if (!page) this.history = [""];
        if (this.history.at(-1)) fields["cursor"] = this.history.at(-1)!;
        if (name === "CreateTransfer" && !this.preview) {
          this.preview = (
            await this.api.send("QuoteTransfer", fields, "", signal)
          ).data;
          this.results = [this.preview];
          return;
        }
        if (this.current?.fields.includes("reference"))
          fields["reference"] = crypto.randomUUID();
      }
      const financial = saved
        ? name !== "Logout"
        : this.current?.verb !== "GET" &&
          [
            "Wallets",
            "Balances",
            "Deposits",
            "Withdrawals",
            "Transfers",
            "Transactions",
            "Settlements",
            "Reconciliation",
          ].includes(this.current?.controller ?? "") &&
          name !== "QuoteTransfer";
      if (financial && this.retry && !saved) {
        this.error = "ابتدا نتیجه درخواست قبلی را بررسی کنید";
        return;
      }
      const intent = saved ?? { name, fields, key: crypto.randomUUID() };
      if (financial) this.save(intent);
      const res = await this.api.send(name, fields, intent.key, signal);
      if (signal.aborted) return;
      const data = res.data;
      if (name === "Register") {
        this.open("Login");
        this.info = "حساب ایجاد شد";
        return;
      }
      if (data?.mfaRequired) {
        this.challenge = data.challengeId;
        this.open("VerifyLogin");
        return;
      }
      if (data?.accessToken) {
        await this.loadUser();
        if (this.router.url === "/") this.open("Dashboard");
        else await this.router.navigateByUrl("/");
        return;
      }
      if (name === "Logout" || name === "EnableMfa") {
        this.retry = undefined;
        this.api.token = "";
        this.me = null;
        this.permissions.clear();
        if (this.router.url === "/Login") this.open("Login");
        else await this.router.navigateByUrl("/Login");
        return;
      }
      this.preview = null;
      this.tag = res.tag ?? "";
      this.cursor = data?.nextCursor ?? "";
      this.statusFilter = "";
      this.results = data?.items ?? (data ? [data] : []);
      this.info = !this.results.length
        ? data
          ? "موردی یافت نشد"
          : "عملیات انجام شد"
        : "";
      if (financial) {
        if (
          res.location &&
          [
            "CreateDeposit",
            "CreateWithdrawal",
            "ExecuteSettlement",
            "RetrySettlement",
            "MatchStatement",
          ].includes(name)
        ) {
          intent.location = res.location;
          this.save(intent);
          await this.poll(intent, signal);
        } else this.save();
      }
    } catch (e: any) {
      if (!signal.aborted) {
        if (e.status === 428 && e.tag && this.form.controls["etag"]) {
          this.form.controls["etag"].setValue(e.tag);
          this.error =
            "نسخه فعلی دریافت شد. پس از بررسی مقادیر دوباره تأیید کنید";
        } else if (name === "VerifyLogin" && e.status === 401) {
          this.form.controls["code"].reset();
          this.error =
            "کد معتبر نیست یا مهلت ورود تمام شده است. کد تازه را وارد کنید یا به ورود برگردید.";
        } else this.fail(e);
        if (
          ((e.status >= 400 && e.status < 500 && e.status !== 429) ||
            e instanceof SyntaxError) &&
          this.retry?.name === name
        )
          this.save();
      }
    } finally {
      if (!signal.aborted) this.busy = false;
      this.cd.markForCheck();
    }
  }
  async poll(intent: Intent, signal: AbortSignal) {
    const name: Fields = {
      CreateDeposit: "GetDeposit",
      CreateWithdrawal: "GetWithdrawal",
      ExecuteSettlement: "GetSettlement",
      RetrySettlement: "GetSettlement",
      MatchStatement: "GetRun",
    };
    try {
      for (let i = 0; i < 8 && !signal.aborted; i++) {
        const data = (
          await this.api.send(
            name[intent.name],
            { id: intent.location!.split("/").pop()! },
            "",
            signal,
          )
        ).data;
        this.results = [data];
        this.cd.markForCheck();
        if (
          !["Pending", "Processing", "Matching", "Unknown"].includes(
            data.status,
          )
        ) {
          this.save();
          return;
        }
        await new Promise((resolve) =>
          setTimeout(resolve, Math.min(8000, 500 * 2 ** i)),
        );
      }
      if (!signal.aborted) {
        this.info = "درخواست ثبت شد. ادامه را از بخش سوابق پیگیری کنید";
        this.save();
      }
    } catch (e) {
      if (!signal.aborted) this.fail(e);
    } finally {
      this.cd.markForCheck();
    }
  }
  page(next: boolean) {
    if (next) this.history.push(this.cursor);
    else this.history.pop();
    this.submit(undefined, true);
  }
}
bootstrapApplication(Admin, {
  providers: [provideRouter([{ path: "**", component: Anchor }])],
});
