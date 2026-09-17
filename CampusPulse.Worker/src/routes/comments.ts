import { Hono } from "hono";
import type { AppEnv, CommentRow } from "../types";
import { adminOnly } from "../middleware/auth";
import { commentResponse } from "../lib/models";
import { integerId } from "../lib/request";

const comments = new Hono<AppEnv>();

comments.get("/", adminOnly, async (c) => {
  const result = await c.env.DB.prepare(
    "SELECT * FROM Comments ORDER BY CreatedDate DESC LIMIT 500",
  ).all<CommentRow>();
  return c.json(result.results.map(commentResponse));
});

comments.get("/:id", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid comment ID.", 400);
  const comment = await c.env.DB.prepare("SELECT * FROM Comments WHERE CommentId = ?")
    .bind(id).first<CommentRow>();
  return comment ? c.json(commentResponse(comment)) : c.text("Comment not found.", 404);
});

comments.delete("/:id", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid comment ID.", 400);
  const result = await c.env.DB.prepare("DELETE FROM Comments WHERE CommentId = ?").bind(id).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Comment not found.", 404);
});

export default comments;
