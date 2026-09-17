import { Hono } from "hono";
import type { AppEnv, CategoryRow } from "../types";
import { adminOnly, writableAccountError } from "../middleware/auth";
import { categoryResponse } from "../lib/models";
import { authUserId, integerId, isAdmin, jsonBody, normalizeString } from "../lib/request";

interface InterestBody {
  userId?: unknown;
  categoryId?: unknown;
}

interface CategoryBody {
  name?: unknown;
}

const categories = new Hono<AppEnv>();

categories.get("/", async (c) => {
  const result = await c.env.DB.prepare(
    "SELECT * FROM Categories ORDER BY Name COLLATE NOCASE",
  ).all<CategoryRow>();
  return c.json(result.results.map(categoryResponse));
});

categories.get("/followed/:userId", async (c) => {
  const requestedId = integerId(c.req.param("userId"));
  if (!requestedId) return c.text("Invalid user ID.", 400);
  if (requestedId !== authUserId(c) && !isAdmin(c)) return c.text("Access denied.", 403);

  const result = await c.env.DB.prepare(
    "SELECT CategoryId FROM UserInterests WHERE UserId = ? ORDER BY CategoryId",
  ).bind(requestedId).all<{ CategoryId: number }>();
  return c.json(result.results.map((row) => row.CategoryId));
});

categories.post("/follow", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const body = await jsonBody<InterestBody>(c);
  const categoryId = typeof body?.categoryId === "number" ? body.categoryId : null;
  if (!categoryId || !Number.isSafeInteger(categoryId) || categoryId <= 0) {
    return c.text("A valid category is required.", 400);
  }
  const category = await c.env.DB.prepare("SELECT CategoryId FROM Categories WHERE CategoryId = ?")
    .bind(categoryId).first();
  if (!category) return c.text("Category not found.", 404);

  await c.env.DB.prepare(`
    INSERT OR IGNORE INTO UserInterests (UserId, CategoryId, CreatedDate)
    VALUES (?, ?, ?)
  `).bind(authUserId(c), categoryId, new Date().toISOString()).run();
  return c.json({ success: true });
});

categories.post("/unfollow", async (c) => {
  const body = await jsonBody<InterestBody>(c);
  const categoryId = typeof body?.categoryId === "number" ? body.categoryId : null;
  if (!categoryId || !Number.isSafeInteger(categoryId) || categoryId <= 0) {
    return c.text("A valid category is required.", 400);
  }
  await c.env.DB.prepare(
    "DELETE FROM UserInterests WHERE UserId = ? AND CategoryId = ?",
  ).bind(authUserId(c), categoryId).run();
  return c.json({ success: true });
});

categories.post("/", adminOnly, async (c) => {
  const body = await jsonBody<CategoryBody>(c);
  const name = normalizeString(body?.name);
  if (!name || name.length > 80) return c.text("A valid category name is required.", 400);
  try {
    await c.env.DB.prepare("INSERT INTO Categories (Name) VALUES (?)").bind(name).run();
  } catch (error) {
    if (String(error).toLowerCase().includes("unique")) {
      return c.text("That category already exists.", 409);
    }
    throw error;
  }
  const category = await c.env.DB.prepare(
    "SELECT * FROM Categories WHERE Name = ? COLLATE NOCASE",
  ).bind(name).first<CategoryRow>();
  return c.json(categoryResponse(category!), 201);
});

categories.delete("/:id", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid category ID.", 400);
  const inUse = await c.env.DB.prepare("SELECT PostId FROM Posts WHERE CategoryId = ? LIMIT 1")
    .bind(id).first();
  if (inUse) return c.text("This category is still used by one or more posts.", 409);
  const result = await c.env.DB.prepare("DELETE FROM Categories WHERE CategoryId = ?").bind(id).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Category not found.", 404);
});

export default categories;
