import { Hono } from "hono";
import type { AppEnv, UserRow } from "../types";
import { adminOnly } from "../middleware/auth";
import { hashPassword, verifyPassword } from "../lib/password";
import { issueAccessToken } from "../lib/jwt";
import { userResponse } from "../lib/models";
import {
  authUserId,
  integerId,
  isAdmin,
  jsonBody,
  normalizeBoolean,
  normalizeString,
} from "../lib/request";

interface CredentialsBody {
  displayName?: unknown;
  email?: unknown;
  password?: unknown;
}

interface ChangePasswordBody {
  currentPassword?: unknown;
  newPassword?: unknown;
}

interface ModerationBody {
  isActive?: unknown;
  isRestricted?: unknown;
}

const users = new Hono<AppEnv>();
const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/u;

async function sessionResponse(row: UserRow, env: AppEnv["Bindings"]) {
  const token = await issueAccessToken(row.UserId, row.Role, env);
  return { ...token, user: userResponse(row) };
}

users.post("/register", async (c) => {
  const body = await jsonBody<CredentialsBody>(c);
  const displayName = normalizeString(body?.displayName);
  const email = normalizeString(body?.email).toLowerCase();
  const password = typeof body?.password === "string" ? body.password : "";

  if (!displayName || !email || !password) {
    return c.text("Display name, email, and password are required.", 400);
  }
  if (displayName.length > 100) return c.text("Display name is too long.", 400);
  if (!emailPattern.test(email) || email.length > 254) return c.text("Enter a valid email address.", 400);
  if (password.length < 8 || password.length > 256) {
    return c.text("Password must be between 8 and 256 characters.", 400);
  }

  const existing = await c.env.DB.prepare(
    "SELECT UserId FROM Users WHERE Email = ? COLLATE NOCASE",
  ).bind(email).first();
  if (existing) return c.text("Email is already registered.", 409);

  const createdDate = new Date().toISOString();
  const passwordHash = await hashPassword(password);
  try {
    await c.env.DB.prepare(`
      INSERT INTO Users
        (DisplayName, Email, PasswordHash, Role, IsActive, IsRestricted, CreatedDate)
      VALUES (?, ?, ?, 'Student', 1, 0, ?)
    `).bind(displayName, email, passwordHash, createdDate).run();
  } catch (error) {
    if (String(error).toLowerCase().includes("unique")) {
      return c.text("Email is already registered.", 409);
    }
    throw error;
  }

  const user = await c.env.DB.prepare(
    "SELECT * FROM Users WHERE Email = ? COLLATE NOCASE",
  ).bind(email).first<UserRow>();
  if (!user) throw new Error("The registered user could not be loaded.");

  return c.json(await sessionResponse(user, c.env), 201);
});

users.post("/login", async (c) => {
  const body = await jsonBody<CredentialsBody>(c);
  const email = normalizeString(body?.email).toLowerCase();
  const password = typeof body?.password === "string" ? body.password : "";
  if (!email || !password) return c.text("Email and password are required.", 400);

  const user = await c.env.DB.prepare(
    "SELECT * FROM Users WHERE Email = ? COLLATE NOCASE",
  ).bind(email).first<UserRow>();
  if (!user) return c.text("Invalid email or password.", 401);

  const verification = await verifyPassword(password, user.PasswordHash);
  if (!verification.valid) return c.text("Invalid email or password.", 401);
  if (!user.IsActive) return c.text("This account has been deactivated.", 401);

  if (verification.needsRehash) {
    user.PasswordHash = await hashPassword(password);
    await c.env.DB.prepare(
      "UPDATE Users SET PasswordHash = ? WHERE UserId = ?",
    ).bind(user.PasswordHash, user.UserId).run();
  }

  return c.json(await sessionResponse(user, c.env));
});

users.get("/", adminOnly, async (c) => {
  const result = await c.env.DB.prepare(
    "SELECT * FROM Users ORDER BY DisplayName COLLATE NOCASE",
  ).all<UserRow>();
  return c.json(result.results.map((row) => userResponse(row)));
});

users.post("/display-names", async (c) => {
  const body = await jsonBody<unknown>(c);
  if (!Array.isArray(body)) return c.text("User IDs are required.", 400);
  const ids = [...new Set(body.filter((value): value is number =>
    typeof value === "number" && Number.isSafeInteger(value) && value > 0))].slice(0, 100);
  if (ids.length === 0) return c.json({});

  const placeholders = ids.map(() => "?").join(", ");
  const result = await c.env.DB.prepare(
    `SELECT UserId, DisplayName FROM Users WHERE UserId IN (${placeholders})`,
  ).bind(...ids).all<{ UserId: number; DisplayName: string }>();
  const response: Record<string, string> = {};
  for (const row of result.results) response[String(row.UserId)] = row.DisplayName;
  return c.json(response);
});

users.get("/:id", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid user ID.", 400);
  const user = await c.env.DB.prepare("SELECT * FROM Users WHERE UserId = ?")
    .bind(id).first<UserRow>();
  if (!user) return c.text("User not found.", 404);
  const includeEmail = id === authUserId(c) || isAdmin(c);
  return c.json(userResponse(user, includeEmail));
});

users.put("/:id/password", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid user ID.", 400);
  if (id !== authUserId(c)) return c.text("You can only change your own password.", 403);

  const body = await jsonBody<ChangePasswordBody>(c);
  const currentPassword = typeof body?.currentPassword === "string" ? body.currentPassword : "";
  const newPassword = typeof body?.newPassword === "string" ? body.newPassword : "";
  if (!currentPassword || !newPassword) {
    return c.text("Current and new passwords are required.", 400);
  }
  if (newPassword.length < 8 || newPassword.length > 256) {
    return c.text("Password must be between 8 and 256 characters.", 400);
  }

  const user = await c.env.DB.prepare("SELECT * FROM Users WHERE UserId = ?")
    .bind(id).first<UserRow>();
  if (!user) return c.text("User not found.", 404);
  if (!(await verifyPassword(currentPassword, user.PasswordHash)).valid) {
    return c.text("Current password is incorrect.", 401);
  }

  await c.env.DB.prepare("UPDATE Users SET PasswordHash = ? WHERE UserId = ?")
    .bind(await hashPassword(newPassword), id).run();
  return c.body(null, 204);
});

users.put("/:id", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid user ID.", 400);
  const body = await jsonBody<ModerationBody>(c);
  const active = normalizeBoolean(body?.isActive);
  const restricted = normalizeBoolean(body?.isRestricted);
  if (active === null || restricted === null) return c.text("Invalid moderation status.", 400);

  const result = await c.env.DB.prepare(
    "UPDATE Users SET IsActive = ?, IsRestricted = ? WHERE UserId = ?",
  ).bind(active ? 1 : 0, restricted ? 1 : 0, id).run();
  if (!result.meta.changes) return c.text("User not found.", 404);

  const user = await c.env.DB.prepare("SELECT * FROM Users WHERE UserId = ?")
    .bind(id).first<UserRow>();
  return c.json(userResponse(user!));
});

export default users;
