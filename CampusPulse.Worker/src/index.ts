import { Hono } from "hono";
import { secureHeaders } from "hono/secure-headers";
import type { AppEnv } from "./types";
import { authenticate } from "./middleware/auth";
import categories from "./routes/categories";
import comments from "./routes/comments";
import events from "./routes/events";
import moderation from "./routes/moderation";
import posts from "./routes/posts";
import reports from "./routes/reports";
import users from "./routes/users";

const app = new Hono<AppEnv>();

app.use("*", secureHeaders());

app.get("/", (c) => c.json({
  service: "CampusPulse API",
  status: "ok",
}));

app.get("/healthz", async (c) => {
  await c.env.DB.prepare("SELECT 1").first();
  return c.json({ status: "healthy" });
});

app.use("/api/*", authenticate);
app.route("/api/users", users);
app.route("/api/posts", posts);
app.route("/api/comments", comments);
app.route("/api/categories", categories);
app.route("/api/events", events);
app.route("/api/reports", reports);
app.route("/api/moderation", moderation);

app.notFound((c) => c.text("Endpoint not found.", 404));

app.onError((error, c) => {
  console.error("Unhandled request error", error);
  return c.text("An unexpected server error occurred.", 500);
});

export default app;
