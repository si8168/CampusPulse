import type { Context } from "hono";
import type { AppEnv } from "../types";

export function integerId(value: string | undefined): number | null {
  if (!value || !/^\d+$/u.test(value)) return null;
  const parsed = Number.parseInt(value, 10);
  return Number.isSafeInteger(parsed) && parsed > 0 ? parsed : null;
}

export function authUserId(c: Context<AppEnv>): number {
  return Number.parseInt(c.get("auth").sub, 10);
}

export function isAdmin(c: Context<AppEnv>): boolean {
  return c.get("auth").role === "Admin";
}

export async function jsonBody<T>(c: Context<AppEnv>): Promise<T | null> {
  try {
    return await c.req.json<T>();
  } catch {
    return null;
  }
}

export function normalizeString(value: unknown): string {
  return typeof value === "string" ? value.trim() : "";
}

export function normalizeBoolean(value: unknown): boolean | null {
  return typeof value === "boolean" ? value : null;
}
