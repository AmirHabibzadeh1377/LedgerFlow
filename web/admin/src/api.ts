import { Injectable } from "@angular/core";
import { operations } from "./operations";
export type Fields = Record<string, string>;
export type Intent = {
  name: string;
  fields: Fields;
  key: string;
  location?: string;
};
@Injectable({ providedIn: "root" })
export class Api {
  token = "";
  tags: Fields = {};
  private renewing?: Promise<void>;
  private expires = 0;
  async send(
    name: string,
    fields: Fields = {},
    key = "",
    signal?: AbortSignal,
  ): Promise<{ data: any; location?: string; tag?: string | null }> {
    if (
      this.token &&
      this.expires <= Date.now() + 15000 &&
      !["Login", "Logout", "VerifyLogin", "Register", "Refresh"].includes(name)
    ) {
      const previous = this.token.split(".")[1];
      this.renewing ??= this.send("Refresh")
        .then(() => {
          const sid = (part: string) =>
            JSON.parse(atob(part.replace(/-/g, "+").replace(/_/g, "/"))).sid;
          if (sid(previous) !== sid(this.token.split(".")[1])) {
            this.token = "";
            throw { code: "UNAUTHENTICATED", status: 401 };
          }
        })
        .finally(() => (this.renewing = undefined));
      await this.renewing;
    }
    const op = operations.find((o) => o.name === name)!;
    const headers: Fields = { "Content-Type": "application/json" };
    if (this.token) headers["Authorization"] = "Bearer " + this.token;
    if (key) headers["Idempotency-Key"] = key;
    if (fields["etag"]) headers["If-Match"] = fields["etag"];
    if (["Refresh", "Logout"].includes(name))
      headers["X-CSRF"] =
        document.cookie.match(/(?:^|; )csrf=([^;]+)/)?.[1] || "";
    const path = op.path.replace(/\{(\w+)\}/g, (_, k) =>
      encodeURIComponent(fields[k]),
    );
    const data: Record<string, any> = {};
    for (const k of [
      ...op.fields,
      ...(name === "ListTransactions"
        ? ["type", "status", "walletId", "currency", "reference", "from", "to"]
        : []),
      "cursor",
      "limit",
    ]) {
      const v = fields[k];
      if (!v) continue;
      data[k] = ["rows", "permissionIds", "roleIds"].includes(k)
        ? JSON.parse(v)
        : v;
    }
    const get = op.verb === "GET";
    const response = await fetch(
      "/api/v1/" + path + (get ? "?" + new URLSearchParams(data) : ""),
      {
        method: op.verb,
        headers,
        body: get || !op.fields.length ? undefined : JSON.stringify(data),
        signal: signal
          ? AbortSignal.any([signal, AbortSignal.timeout(20000)])
          : AbortSignal.timeout(20000),
      },
    );
    if (response.status === 204) return { data: null };
    if (name === "ExportTransactions" && response.ok) {
      const url = URL.createObjectURL(await response.blob());
      const link = document.createElement("a");
      link.href = url;
      link.download = "transactions.csv";
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 2000);
      return { data: null };
    }
    const result = await response.json();
    if (!response.ok) throw { ...result, tag: response.headers.get("etag") };
    if (result.accessToken) {
      this.token = result.accessToken;
      this.expires = Date.parse(result.expiresAt);
    }
    const tag = response.headers.get("etag");
    if (tag) this.tags[path] = tag;
    return {
      data: result,
      location: response.headers.get("location") ?? undefined,
      tag,
    };
  }
}
