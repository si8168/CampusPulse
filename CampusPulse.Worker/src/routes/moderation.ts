import { Hono } from "hono";
import type { AppEnv, ReportRow } from "../types";
import { adminOnly } from "../middleware/auth";
import { reportResponse } from "../lib/models";
import { integerId } from "../lib/request";
import { createReport } from "./reports";

const moderation = new Hono<AppEnv>();

moderation.get("/reports", adminOnly, async (c) => {
  const result = await c.env.DB.prepare(
    "SELECT * FROM Reports ORDER BY CreatedDate DESC LIMIT 500",
  ).all<ReportRow>();
  return c.json(result.results.map(reportResponse));
});

moderation.post("/reports", createReport);

moderation.put("/reports/:id/resolve", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid report ID.", 400);
  const result = await c.env.DB.prepare(
    "UPDATE Reports SET Status = 'Resolved' WHERE ReportId = ?",
  ).bind(id).run();
  return result.meta.changes ? c.json({ success: true }) : c.text("Report not found.", 404);
});

moderation.put("/reports/:id/dismiss", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid report ID.", 400);
  const result = await c.env.DB.prepare(
    "UPDATE Reports SET Status = 'Dismissed' WHERE ReportId = ?",
  ).bind(id).run();
  return result.meta.changes ? c.json({ success: true }) : c.text("Report not found.", 404);
});

moderation.delete("/content/:targetType/:targetId", adminOnly, async (c) => {
  const type = c.req.param("targetType").toLowerCase();
  const id = integerId(c.req.param("targetId"));
  if (!id || (type !== "post" && type !== "comment")) {
    return c.text("A valid content target is required.", 400);
  }
  const canonical = type === "post" ? "Post" : "Comment";
  const exists = type === "post"
    ? await c.env.DB.prepare("SELECT PostId FROM Posts WHERE PostId = ?").bind(id).first()
    : await c.env.DB.prepare("SELECT CommentId FROM Comments WHERE CommentId = ?").bind(id).first();
  if (!exists) return c.text("Content not found.", 404);

  await c.env.DB.batch([
    type === "post"
      ? c.env.DB.prepare("UPDATE Posts SET IsHidden = 1 WHERE PostId = ?").bind(id)
      : c.env.DB.prepare("DELETE FROM Comments WHERE CommentId = ?").bind(id),
    c.env.DB.prepare(`
      UPDATE Reports SET Status = 'Resolved'
      WHERE TargetType = ? AND TargetId = ? AND Status = 'Pending'
    `).bind(canonical, id),
  ]);
  return c.json({ success: true });
});

export default moderation;
