import { Hono, type Context } from "hono";
import type { AppEnv, ReportRow } from "../types";
import { adminOnly } from "../middleware/auth";
import { reportResponse } from "../lib/models";
import { authUserId, integerId, jsonBody, normalizeString } from "../lib/request";

interface CreateReportBody {
  reportedByUserId?: unknown;
  targetType?: unknown;
  targetId?: unknown;
  reason?: unknown;
}

interface StatusBody {
  status?: unknown;
}

const reports = new Hono<AppEnv>();

function targetType(value: unknown): "Post" | "Comment" | "User" | null {
  switch (normalizeString(value).toLowerCase()) {
    case "post": return "Post";
    case "comment": return "Comment";
    case "user": return "User";
    default: return null;
  }
}

function reportStatus(value: unknown): "Pending" | "Resolved" | "Dismissed" | null {
  switch (normalizeString(value).toLowerCase()) {
    case "pending": return "Pending";
    case "resolved": return "Resolved";
    case "dismissed": return "Dismissed";
    default: return null;
  }
}

export async function listReports(c: Context<AppEnv>) {
  const clauses: string[] = [];
  const values: unknown[] = [];

  const requestedStatus = c.req.query("status");
  if (requestedStatus) {
    const normalized = reportStatus(requestedStatus);
    if (!normalized) return c.text("Invalid report status.", 400);
    clauses.push("Status = ?");
    values.push(normalized);
  }

  const requestedType = c.req.query("targetType");
  if (requestedType) {
    const normalized = targetType(requestedType);
    const requestedTargetId = integerId(c.req.query("targetId"));
    if (!normalized || !requestedTargetId) return c.text("A valid report target is required.", 400);
    clauses.push("TargetType = ?", "TargetId = ?");
    values.push(normalized, requestedTargetId);
  }

  const startDate = c.req.query("startDate");
  if (startDate) {
    const parsed = new Date(startDate);
    if (Number.isNaN(parsed.getTime())) return c.text("Invalid start date.", 400);
    clauses.push("CreatedDate >= ?");
    values.push(parsed.toISOString());
  }
  const endDate = c.req.query("endDate");
  if (endDate) {
    const parsed = new Date(endDate);
    if (Number.isNaN(parsed.getTime())) return c.text("Invalid end date.", 400);
    clauses.push("CreatedDate <= ?");
    values.push(parsed.toISOString());
  }

  const where = clauses.length ? `WHERE ${clauses.join(" AND ")}` : "";
  const result = await c.env.DB.prepare(`
    SELECT * FROM Reports ${where} ORDER BY CreatedDate DESC LIMIT 500
  `).bind(...values).all<ReportRow>();
  return c.json(result.results.map(reportResponse));
}

async function validateTarget(
  db: D1Database,
  type: "Post" | "Comment" | "User",
  id: number,
  reporterId: number,
): Promise<string | null> {
  if (type === "Post") {
    const post = await db.prepare("SELECT UserId FROM Posts WHERE PostId = ? AND IsHidden = 0")
      .bind(id).first<{ UserId: number }>();
    if (!post) return "This post is no longer available to report.";
    return post.UserId === reporterId ? "You cannot report your own post." : null;
  }
  if (type === "Comment") {
    const comment = await db.prepare(`
      SELECT c.UserId
      FROM Comments c
      INNER JOIN Posts p ON p.PostId = c.PostId
      WHERE c.CommentId = ? AND p.IsHidden = 0
    `).bind(id).first<{ UserId: number }>();
    if (!comment) return "This comment is no longer available to report.";
    return comment.UserId === reporterId ? "You cannot report your own comment." : null;
  }
  const user = await db.prepare("SELECT UserId FROM Users WHERE UserId = ?").bind(id).first();
  if (!user) return "This user is no longer available to report.";
  return id === reporterId ? "You cannot report your own account." : null;
}

export async function createReport(c: Context<AppEnv>) {
  const body = await jsonBody<CreateReportBody>(c);
  const normalizedType = targetType(body?.targetType);
  const requestedTargetId = typeof body?.targetId === "number" && Number.isSafeInteger(body.targetId)
    ? body.targetId
    : 0;
  const reason = normalizeString(body?.reason);
  if (!normalizedType || requestedTargetId <= 0) return c.text("A valid report target is required.", 400);
  if (!reason || reason.length > 1000) return c.text("A report reason of 1,000 characters or fewer is required.", 400);

  const reporterId = authUserId(c);
  const validationError = await validateTarget(c.env.DB, normalizedType, requestedTargetId, reporterId);
  if (validationError) return c.text(validationError, 400);

  try {
    const inserted = await c.env.DB.prepare(`
      INSERT INTO Reports
        (ReportedByUserId, TargetType, TargetId, Reason, Status, CreatedDate)
      VALUES (?, ?, ?, ?, 'Pending', ?)
    `).bind(reporterId, normalizedType, requestedTargetId, reason, new Date().toISOString()).run();
    const report = await c.env.DB.prepare("SELECT * FROM Reports WHERE ReportId = ?")
      .bind(inserted.meta.last_row_id).first<ReportRow>();
    return c.json(reportResponse(report!), 201);
  } catch (error) {
    if (String(error).toLowerCase().includes("unique")) {
      return c.text("You have already submitted a pending report for this item.", 409);
    }
    throw error;
  }
}

reports.get("/", adminOnly, listReports);
reports.post("/", createReport);

reports.get("/:id", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid report ID.", 400);
  const report = await c.env.DB.prepare("SELECT * FROM Reports WHERE ReportId = ?")
    .bind(id).first<ReportRow>();
  return report ? c.json(reportResponse(report)) : c.text("Report not found.", 404);
});

reports.put("/:id/status", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid report ID.", 400);
  const body = await jsonBody<StatusBody>(c);
  const status = reportStatus(body?.status);
  if (!status) return c.text("Invalid report status.", 400);
  const result = await c.env.DB.prepare("UPDATE Reports SET Status = ? WHERE ReportId = ?")
    .bind(status, id).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Report not found.", 404);
});

reports.put("/content/:targetType/:targetId/hide", adminOnly, async (c) => {
  const type = targetType(c.req.param("targetType"));
  const id = integerId(c.req.param("targetId"));
  if (!type || !id || type === "User") return c.text("Only post and comment content can be removed.", 400);

  const exists = type === "Post"
    ? await c.env.DB.prepare("SELECT PostId FROM Posts WHERE PostId = ?").bind(id).first()
    : await c.env.DB.prepare("SELECT CommentId FROM Comments WHERE CommentId = ?").bind(id).first();
  if (!exists) return c.text("Content not found.", 404);

  await c.env.DB.batch([
    type === "Post"
      ? c.env.DB.prepare("UPDATE Posts SET IsHidden = 1 WHERE PostId = ?").bind(id)
      : c.env.DB.prepare("DELETE FROM Comments WHERE CommentId = ?").bind(id),
    c.env.DB.prepare(`
      UPDATE Reports SET Status = 'Resolved'
      WHERE TargetType = ? AND TargetId = ? AND Status = 'Pending'
    `).bind(type, id),
  ]);
  return c.body(null, 204);
});

reports.put("/content/:targetType/:targetId/restore", adminOnly, async (c) => {
  const type = targetType(c.req.param("targetType"));
  const id = integerId(c.req.param("targetId"));
  if (type !== "Post" || !id) return c.text("Only posts can be restored.", 400);
  const result = await c.env.DB.prepare("UPDATE Posts SET IsHidden = 0 WHERE PostId = ?")
    .bind(id).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Post not found.", 404);
});

reports.put("/posts/:postId/flag", async (c) => {
  const id = integerId(c.req.param("postId"));
  if (!id) return c.text("Invalid post ID.", 400);
  const result = await c.env.DB.prepare("UPDATE Posts SET IsFlagged = 1 WHERE PostId = ?")
    .bind(id).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Post not found.", 404);
});

export default reports;
