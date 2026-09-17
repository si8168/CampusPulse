import type { MiddlewareHandler } from "hono";
import type { AppEnv } from "../types";
import { verifyAccessToken } from "../lib/jwt";

const publicPaths = new Set([
  "/api/users/login",
  "/api/users/register",
]);

export const authenticate: MiddlewareHandler<AppEnv> = async (c, next) => {
  if (publicPaths.has(c.req.path)) {
    await next();
    return;
  }

  const authorization = c.req.header("Authorization");
  if (!authorization?.startsWith("Bearer ")) {
    return c.text("Authentication is required.", 401);
  }

  try {
    const claims = await verifyAccessToken(authorization.slice(7).trim(), c.env);
    const userId = Number.parseInt(claims.sub, 10);
    const currentUser = await c.env.DB.prepare(
      "SELECT Role, IsActive FROM Users WHERE UserId = ?",
    ).bind(userId).first<{ Role: "Student" | "Admin"; IsActive: number }>();

    if (!currentUser || !currentUser.IsActive) {
      return c.text("This account is not available.", 401);
    }

    c.set("auth", { ...claims, role: currentUser.Role });
    await next();
  } catch {
    return c.text("The access token is invalid or has expired.", 401);
  }
};

export const adminOnly: MiddlewareHandler<AppEnv> = async (c, next) => {
  if (c.get("auth").role !== "Admin") {
    return c.text("Administrator access is required.", 403);
  }
  await next();
};

export async function writableAccountError(c: Parameters<MiddlewareHandler<AppEnv>>[0]) {
  const userId = Number.parseInt(c.get("auth").sub, 10);
  const user = await c.env.DB.prepare(
    "SELECT IsActive, IsRestricted FROM Users WHERE UserId = ?",
  ).bind(userId).first<{ IsActive: number; IsRestricted: number }>();

  if (!user?.IsActive) return c.text("This account is not available.", 401);
  if (user.IsRestricted) return c.text("This account is currently restricted.", 403);
  return null;
}
