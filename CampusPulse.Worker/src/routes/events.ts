import { Hono } from "hono";
import type { AppEnv, EventRegistrationRow, EventRow } from "../types";
import { adminOnly, writableAccountError } from "../middleware/auth";
import { eventRegistrationResponse, eventResponse } from "../lib/models";
import {
  authUserId,
  integerId,
  isAdmin,
  jsonBody,
  normalizeString,
} from "../lib/request";

interface EventBody {
  title?: unknown;
  description?: unknown;
  location?: unknown;
  eventDate?: unknown;
}

const events = new Hono<AppEnv>();

events.get("/", async (c) => {
  const result = await c.env.DB.prepare(
    "SELECT * FROM Events ORDER BY EventDate LIMIT 250",
  ).all<EventRow>();
  return c.json(result.results.map(eventResponse));
});

events.get("/user/:userId", async (c) => {
  const userId = integerId(c.req.param("userId"));
  if (!userId) return c.text("Invalid user ID.", 400);
  if (userId !== authUserId(c) && !isAdmin(c)) return c.text("Access denied.", 403);
  const result = await c.env.DB.prepare(`
    SELECT e.*
    FROM Events e
    INNER JOIN EventRegistrations r ON r.EventId = e.EventId
    WHERE r.UserId = ?
    ORDER BY e.EventDate
    LIMIT 250
  `).bind(userId).all<EventRow>();
  return c.json(result.results.map(eventResponse));
});

events.get("/:id/attendance", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid event ID.", 400);
  const count = await c.env.DB.prepare(
    "SELECT COUNT(*) AS Count FROM EventRegistrations WHERE EventId = ?",
  ).bind(id).first<{ Count: number }>();
  return c.json(count?.Count ?? 0);
});

events.get("/:id/registered", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid event ID.", 400);
  const registration = await c.env.DB.prepare(
    "SELECT RegistrationId FROM EventRegistrations WHERE EventId = ? AND UserId = ?",
  ).bind(id, authUserId(c)).first();
  return c.json(Boolean(registration));
});

events.get("/:id/registrations", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid event ID.", 400);
  const result = await c.env.DB.prepare(
    "SELECT * FROM EventRegistrations WHERE EventId = ? ORDER BY RegistrationDate",
  ).bind(id).all<EventRegistrationRow>();
  return c.json(result.results.map(eventRegistrationResponse));
});

events.get("/:id", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid event ID.", 400);
  const event = await c.env.DB.prepare("SELECT * FROM Events WHERE EventId = ?")
    .bind(id).first<EventRow>();
  return event ? c.json(eventResponse(event)) : c.text("Event not found.", 404);
});

events.post("/", adminOnly, async (c) => {
  const body = await jsonBody<EventBody>(c);
  const title = normalizeString(body?.title);
  const description = normalizeString(body?.description);
  const location = normalizeString(body?.location);
  const requestedDate = normalizeString(body?.eventDate);
  const eventDate = new Date(requestedDate);
  if (!title || title.length > 200) return c.text("A valid event title is required.", 400);
  if (description.length > 10_000) return c.text("The event description is too long.", 400);
  if (!location || location.length > 300) return c.text("A valid event location is required.", 400);
  if (!requestedDate || Number.isNaN(eventDate.getTime())) return c.text("A valid event date is required.", 400);

  const now = new Date().toISOString();
  const inserted = await c.env.DB.prepare(`
    INSERT INTO Events
      (Title, Description, Location, EventDate, CreatedByUserId, CreatedDate)
    VALUES (?, ?, ?, ?, ?, ?)
  `).bind(
    title,
    description,
    location,
    eventDate.toISOString(),
    authUserId(c),
    now,
  ).run();
  const event = await c.env.DB.prepare("SELECT * FROM Events WHERE EventId = ?")
    .bind(inserted.meta.last_row_id).first<EventRow>();
  return c.json(eventResponse(event!), 201);
});

events.post("/:id/join", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const eventId = integerId(c.req.param("id"));
  if (!eventId) return c.text("Invalid event ID.", 400);
  const event = await c.env.DB.prepare("SELECT EventId FROM Events WHERE EventId = ?")
    .bind(eventId).first();
  if (!event) return c.text("Event not found.", 404);
  try {
    await c.env.DB.prepare(`
      INSERT INTO EventRegistrations (EventId, UserId, RegistrationDate)
      VALUES (?, ?, ?)
    `).bind(eventId, authUserId(c), new Date().toISOString()).run();
  } catch (error) {
    if (String(error).toLowerCase().includes("unique")) {
      return c.text("Already registered.", 409);
    }
    throw error;
  }
  return c.json({ success: true });
});

events.delete("/:id/leave", async (c) => {
  const eventId = integerId(c.req.param("id"));
  if (!eventId) return c.text("Invalid event ID.", 400);
  const result = await c.env.DB.prepare(
    "DELETE FROM EventRegistrations WHERE EventId = ? AND UserId = ?",
  ).bind(eventId, authUserId(c)).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Registration not found.", 404);
});

events.delete("/:id", adminOnly, async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid event ID.", 400);
  const result = await c.env.DB.prepare("DELETE FROM Events WHERE EventId = ?").bind(id).run();
  return result.meta.changes ? c.body(null, 204) : c.text("Event not found.", 404);
});

export default events;
