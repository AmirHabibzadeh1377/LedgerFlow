import {
  Component,
  inject,
  Input,
  ChangeDetectorRef,
  output,
} from "@angular/core";
import { RouterLink } from "@angular/router";
import { Api, Fields } from "./api";
import { labels, names } from "./labels";

@Component({
  selector: "lf-overview",
  imports: [RouterLink],
  templateUrl: "./overview.html",
})
export class Overview {
  review = output<{ name: string; row: any }>();
  @Input({ required: true }) rights!: Set<string>;
  api = inject(Api);
  cd = inject(ChangeDetectorRef);
  labels = labels;
  names = names;
  @Input() currency = "IRR";
  @Input() days = 7;
  stamp = "";
  busy = false;
  cards: { label: string; value: string }[] = [];
  series: { label: string; deposit: string; withdrawal: string }[] = [];
  max = 1n;
  links: {
    title: string;
    route: string;
    items: { title: string; detail: string; row: any; review: string }[];
  }[] = [];
  warnings: string[] = [];
  errors: string[] = [];
  health: { name: string; ok: boolean }[] = [];
  range: Fields = {};
  controller = new AbortController();
  timer?: number;
  ngOnInit() {
    this.reload();
    this.timer = window.setInterval(() => this.check(), 60000);
  }
  ngOnDestroy() {
    this.controller.abort();
    clearInterval(this.timer);
  }
  async check() {
    const signal = this.controller.signal;
    const results = await Promise.all(
      [
        ["live", "API"],
        ["ready", "SQL Server"],
        ["worker", "Worker · RabbitMQ"],
        ["cache", "Redis"],
      ].map(async ([path, name]) => {
        try {
          const r = await fetch("/health/" + path, {
            cache: "no-store",
            signal: AbortSignal.any([signal, AbortSignal.timeout(4000)]),
          });
          return {
            name,
            ok: r.ok && !r.headers.get("Content-Type")?.includes("html"),
          };
        } catch {
          return { name, ok: false };
        }
      }),
    );
    if (!signal.aborted) {
      this.health = results;
      this.cd.markForCheck();
    }
  }
  fmt(n: string | number) {
    return BigInt(n).toLocaleString("fa-IR");
  }
  height(n: string) {
    return Number((BigInt(n) * 100n) / this.max);
  }
  async export() {
    try {
      await this.api.send(
        "ExportTransactions",
        this.range,
        "",
        this.controller.signal,
      );
    } catch {
      this.errors.push("دریافت فایل ممکن نشد. بازه را کوتاه‌تر کنید.");
      this.cd.markForCheck();
    }
  }
  async reload() {
    if (this.busy) return;
    this.busy = true;
    this.errors = [];
    this.warnings = [];
    this.cards = [];
    this.links = [];
    this.series = [];
    this.max = 1n;
    const now = new Date(),
      day = 86400000,
      offset = 210 * 60000;
    const start =
      Math.floor((+now + offset) / day) * day - offset - (this.days - 1) * day;
    const { currency } = this,
      to = now.toISOString(),
      from = new Date(start).toISOString();
    this.range = { from, to, currency };
    this.stamp = now.toLocaleString("fa-IR", { timeZone: "Asia/Tehran" });
    const signal = this.controller.signal;
    void this.check();
    const card = (label: string, value: any) =>
      this.cards.push({ label, value: this.fmt(value) });
    const run = async (op: string, args: Fields, done: (r: any) => void) => {
      if (!this.rights.has(op)) return;
      try {
        const { data } = await this.api.send(op, args, "", signal);
        if (!signal.aborted) done(data);
      } catch {
        if (!signal.aborted)
          this.errors.push("دریافت " + names[op] + " ناموفق بود");
      }
    };
    await run("Summary", this.range, (r) => {
      card("خالص دارایی بانک و درگاه", r.assetsMinor);
      card("بدهی به کیف‌ها", r.liabilitiesMinor);
      card("گردش ثبت‌شده", r.postedVolumeMinor);
      card("خالص واریز و برداشت", r.netFlowMinor);
      const s = r.byStatus;
      card("موفق", s.posted ?? 0);
      card("ناموفق", s.failed ?? 0);
      card(
        "در انتظار یا نامشخص",
        (s.pending ?? 0) + (s.processing ?? 0) + (s.unknown ?? 0),
      );
      card("هشدار سرعت تراکنش", r.velocityAlerts);
      if (r.velocityAlerts)
        this.warnings.push(
          "تکرار سریع عملیات خروجی در این دوره شناسایی شد. گزارش تراکنش‌ها را بررسی کنید.",
        );
      if (r.assetsMinor !== r.liabilitiesMinor)
        this.warnings.push(
          "دارایی و بدهی هم‌خوانی ندارند. تراز دفتر باید بررسی شود.",
        );
      for (let i = 0; i < this.days; i++) {
        const d = new Date(start + offset + i * day);
        const point = r.daily.find(
          (p: any) => p.day === d.toISOString().slice(0, 10),
        );
        const deposit = point?.deposit ?? "0",
          withdrawal = point?.withdrawal ?? "0";
        for (const v of [deposit, withdrawal])
          if (BigInt(v) > this.max) this.max = BigInt(v);
        this.series.push({
          label: d.toLocaleDateString("fa-IR", {
            month: "numeric",
            day: "numeric",
            timeZone: "UTC",
          }),
          deposit,
          withdrawal,
        });
      }
    });
    await run("TrialBalance", { currency, asOf: to }, (r) => {
      card("بدهکار", r.totalDebitMinor);
      card("بستانکار", r.totalCreditMinor);
      card(
        "اختلاف تراز",
        BigInt(r.totalDebitMinor) - BigInt(r.totalCreditMinor),
      );
    });
    const list = async (
      op: string,
      title: string,
      args: Fields = {},
      filter: (x: any) => boolean = () => true,
    ) => {
      await run(op, { ...args, limit: "20" }, (r) => {
        const rows = r.items.filter(filter);
        this.links.push({
          title,
          route: op,
          items: rows.slice(0, 6).map((x: any) => ({
            row: x,
            review:
              op === "ListDeposits"
                ? "SimulateDeposit"
                : op === "ListWithdrawals"
                  ? "SimulateWithdrawal"
                  : op === "DifferenceReport"
                    ? "ResolveDifference"
                    : "",
            title:
              x.email ||
              x.name ||
              names[x.action] ||
              x.action ||
              labels[x.kind] ||
              x.kind ||
              labels[x.type] ||
              x.type ||
              x.currency ||
              x.id,
            detail: [
              x.providerRef,
              x.roles?.join(" / "),
              x.email ? (x.mfaEnabled ? "دومرحله‌ای" : "تک‌مرحله‌ای") : "",
              x.amountMinor ? this.fmt(x.amountMinor) : "",
              x.netMinor ? this.fmt(x.netMinor) + " " + x.currency : "",
              labels[x.status] || x.status || x.outcome,
              x.createdAt
                ? new Date(x.createdAt).toLocaleDateString("fa-IR", {
                    timeZone: "Asia/Tehran",
                  })
                : "",
            ]
              .filter(Boolean)
              .join(" · "),
          })),
        });
        if (op === "ListUsers") {
          card("کاربران صفحهٔ اخیر", rows.length);
          card(
            "بدون تأیید دومرحله‌ای",
            rows.filter((x: any) => !x.mfaEnabled).length,
          );
          card(
            "غیرفعال",
            rows.filter((x: any) => x.status === "Disabled").length,
          );
        }
        if (op === "ListAudit") {
          const suspicious = rows.filter((x: any) =>
            ["UNAUTHENTICATED", "FORBIDDEN", "RATE_LIMITED", "LOCKED"].includes(
              x.outcome,
            ),
          );
          if (suspicious.length)
            this.warnings.push(
              this.fmt(suspicious.length) +
                " هشدار امنیتی در رویدادهای اخیر · " +
                [
                  ...new Set(
                    suspicious.map((x: any) => names[x.action] || x.action),
                  ),
                ].join("، "),
            );
          card(
            "رویدادهای ناموفق در صفحه",
            rows.filter((x: any) => x.outcome !== "Success").length,
          );
        }
      });
    };
    if (this.rights.has("SimulateDeposit"))
      await list(
        "ListDeposits",
        "واریزهای منتظر نتیجه",
        {},
        (x) => !!x.providerRef && ["Unknown", "Processing"].includes(x.status),
      );
    if (this.rights.has("SimulateWithdrawal"))
      await list(
        "ListWithdrawals",
        "برداشت‌های منتظر نتیجه",
        {},
        (x) => !!x.providerRef && ["Unknown", "Processing"].includes(x.status),
      );
    await list("ListUsers", "کاربران جدید");
    await list("ListRoles", "نقش‌های سازمانی");
    await list("TransactionReport", "تراکنش‌های اخیر", this.range);
    await list("SettlementReport", "وضعیت تسویه", this.range);
    await list("ListSettlements", "نیازمند تأیید یا اجرا", {}, (x) =>
      ["Draft", "Approved", "Failed"].includes(x.status),
    );
    await list(
      "DifferenceReport",
      "مغایرت‌های باز",
      this.range,
      (x) => x.status === "Open",
    );
    await list("ListAudit", "آخرین فعالیت‌ها", { from, to });
    this.busy = false;
    this.cd.markForCheck();
  }
}
