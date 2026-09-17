import { Hono } from "hono";
import type { AppEnv, CommentRow, PostRow } from "../types";
import { writableAccountError } from "../middleware/auth";
import { commentResponse, postResponse } from "../lib/models";
import {
  authUserId,
  integerId,
  isAdmin,
  jsonBody,
  normalizeString,
} from "../lib/request";

interface PostBody {
  title?: unknown;
  content?: unknown;
  categoryId?: unknown;
  category?: unknown;
}

const posts = new Hono<AppEnv>();

const postSelect = `
  SELECT
    p.PostId,
    p.SeedKey,
    p.UserId,
    p.Title,
    p.Content,
    p.CategoryId,
    COALESCE(c.Name, p.Category) AS Category,
    p.CreatedDate,
    p.UpdatedDate,
    p.IsHidden,
    p.UserId AS AuthorId,
    COALESCE(u.DisplayName, p.AuthorName, 'Unknown user') AS AuthorName,
    p.IsFlagged
  FROM Posts p
  LEFT JOIN Categories c ON c.CategoryId = p.CategoryId
  LEFT JOIN Users u ON u.UserId = p.UserId
`;

posts.get("/", async (c) => {
  const includeFlagged = c.req.query("includeFlagged")?.toLowerCase() === "true" && isAdmin(c);
  const query = `${postSelect}
    WHERE p.IsHidden = 0 ${includeFlagged ? "" : "AND p.IsFlagged = 0"}
    ORDER BY p.CreatedDate DESC
    LIMIT 250`;
  const result = await c.env.DB.prepare(query).all<PostRow>();
  return c.json(result.results.map(postResponse));
});

posts.get("/user/:userId", async (c) => {
  const userId = integerId(c.req.param("userId"));
  if (!userId) return c.text("Invalid user ID.", 400);
  const result = await c.env.DB.prepare(`${postSelect}
    WHERE p.UserId = ? AND p.IsHidden = 0
    ORDER BY p.CreatedDate DESC
    LIMIT 250`).bind(userId).all<PostRow>();
  return c.json(result.results.map(postResponse));
});

posts.get("/activity-counts/:userId", async (c) => {
  const userId = integerId(c.req.param("userId"));
  if (!userId) return c.text("Invalid user ID.", 400);
  if (userId !== authUserId(c) && !isAdmin(c)) return c.text("Access denied.", 403);
  const result = await c.env.DB.prepare(`
    SELECT
      (SELECT COUNT(*) FROM Comments WHERE UserId = ?) AS CommentCount,
      (SELECT COUNT(*) FROM Reactions WHERE UserId = ? AND ReactionType = 'Like') AS LikeCount
  `).bind(userId, userId).first<{ CommentCount: number; LikeCount: number }>();
  return c.json({ commentCount: result?.CommentCount ?? 0, likeCount: result?.LikeCount ?? 0 });
});

posts.get("/:id/owned", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid post ID.", 400);
  const post = await c.env.DB.prepare(`${postSelect} WHERE p.PostId = ? AND p.UserId = ?`)
    .bind(id, authUserId(c)).first<PostRow>();
  return post ? c.json(postResponse(post)) : c.text("Post not found.", 404);
});

posts.get("/:id/comments", async (c) => {
  const postId = integerId(c.req.param("id"));
  if (!postId) return c.text("Invalid post ID.", 400);
  const result = await c.env.DB.prepare(`
    SELECT
      c.CommentId,
      c.PostId,
      c.UserId,
      c.Content,
      c.CreatedDate,
      COALESCE(u.DisplayName, 'Unknown user') AS AuthorDisplayName
    FROM Comments c
    LEFT JOIN Users u ON u.UserId = c.UserId
    WHERE c.PostId = ?
    ORDER BY c.CreatedDate
    LIMIT 500
  `).bind(postId).all<CommentRow & { AuthorDisplayName: string }>();
  return c.json(result.results.map((row) => ({
    comment: commentResponse(row),
    authorDisplayName: row.AuthorDisplayName,
  })));
});

posts.get("/:id", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid post ID.", 400);
  const post = await c.env.DB.prepare(`${postSelect} WHERE p.PostId = ?`)
    .bind(id).first<PostRow>();
  if (!post) return c.text("Post not found.", 404);
  if (post.IsHidden && post.UserId !== authUserId(c) && !isAdmin(c)) {
    return c.text("Post not found.", 404);
  }
  return c.json(postResponse(post));
});

posts.post("/", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const body = await jsonBody<PostBody>(c);
  const title = normalizeString(body?.title);
  const content = normalizeString(body?.content);
  const requestedCategoryId = typeof body?.categoryId === "number" ? body.categoryId : 0;
  const requestedCategory = normalizeString(body?.category);

  if (!title || title.length > 200) return c.text("A title of 200 characters or fewer is required.", 400);
  if (!content || content.length > 10_000) return c.text("Post content is required and must be 10,000 characters or fewer.", 400);

  const category = requestedCategoryId > 0
    ? await c.env.DB.prepare("SELECT CategoryId, Name FROM Categories WHERE CategoryId = ?")
      .bind(requestedCategoryId).first<{ CategoryId: number; Name: string }>()
    : await c.env.DB.prepare("SELECT CategoryId, Name FROM Categories WHERE Name = ? COLLATE NOCASE")
      .bind(requestedCategory).first<{ CategoryId: number; Name: string }>();
  if (!category) return c.text("A valid post category is required.", 400);

  const userId = authUserId(c);
  const author = await c.env.DB.prepare("SELECT DisplayName FROM Users WHERE UserId = ?")
    .bind(userId).first<{ DisplayName: string }>();
  const now = new Date().toISOString();
  const inserted = await c.env.DB.prepare(`
    INSERT INTO Posts
      (SeedKey, UserId, Title, Content, CategoryId, Category, CreatedDate,
       UpdatedDate, IsHidden, AuthorId, AuthorName, IsFlagged)
    VALUES (NULL, ?, ?, ?, ?, ?, ?, ?, 0, ?, ?, 0)
  `).bind(
    userId,
    title,
    content,
    category.CategoryId,
    category.Name,
    now,
    now,
    userId,
    author?.DisplayName ?? "Unknown user",
  ).run();

  const post = await c.env.DB.prepare(`${postSelect} WHERE p.PostId = ?`)
    .bind(inserted.meta.last_row_id).first<PostRow>();
  return c.json(postResponse(post!), 201);
});

posts.put("/comments/:commentId", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const commentId = integerId(c.req.param("commentId"));
  if (!commentId) return c.text("Invalid comment ID.", 400);
  const body = await jsonBody<unknown>(c);
  const content = normalizeString(body);
  if (!content || content.length > 500) return c.text("A comment must be between 1 and 500 characters.", 400);

  const comment = await c.env.DB.prepare("SELECT * FROM Comments WHERE CommentId = ?")
    .bind(commentId).first<CommentRow>();
  if (!comment) return c.text("Comment not found.", 404);
  if (comment.UserId !== authUserId(c)) return c.text("You can only edit your own comment.", 403);

  await c.env.DB.prepare("UPDATE Comments SET Content = ? WHERE CommentId = ?")
    .bind(content, commentId).run();
  comment.Content = content;
  return c.json(commentResponse(comment));
});

posts.delete("/comments/:commentId", async (c) => {
  const commentId = integerId(c.req.param("commentId"));
  if (!commentId) return c.text("Invalid comment ID.", 400);
  const comment = await c.env.DB.prepare("SELECT UserId FROM Comments WHERE CommentId = ?")
    .bind(commentId).first<{ UserId: number }>();
  if (!comment) return c.text("Comment not found.", 404);
  if (comment.UserId !== authUserId(c) && !isAdmin(c)) return c.text("Access denied.", 403);
  await c.env.DB.prepare("DELETE FROM Comments WHERE CommentId = ?").bind(commentId).run();
  return c.body(null, 204);
});

posts.put("/:id", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid post ID.", 400);
  const body = await jsonBody<PostBody>(c);
  const title = normalizeString(body?.title);
  const content = normalizeString(body?.content);
  if (!title || title.length > 200 || !content || content.length > 10_000) {
    return c.text("A valid title and content are required.", 400);
  }

  const owner = await c.env.DB.prepare("SELECT UserId FROM Posts WHERE PostId = ?")
    .bind(id).first<{ UserId: number }>();
  if (!owner) return c.text("Post not found.", 404);
  if (owner.UserId !== authUserId(c)) return c.text("You can only edit your own post.", 403);

  await c.env.DB.prepare("UPDATE Posts SET Title = ?, Content = ?, UpdatedDate = ? WHERE PostId = ?")
    .bind(title, content, new Date().toISOString(), id).run();
  return c.body(null, 204);
});

posts.delete("/:id", async (c) => {
  const id = integerId(c.req.param("id"));
  if (!id) return c.text("Invalid post ID.", 400);
  const post = await c.env.DB.prepare("SELECT UserId FROM Posts WHERE PostId = ?")
    .bind(id).first<{ UserId: number }>();
  if (!post) return c.text("Post not found.", 404);
  if (post.UserId !== authUserId(c) && !isAdmin(c)) return c.text("Access denied.", 403);
  await c.env.DB.prepare("DELETE FROM Posts WHERE PostId = ?").bind(id).run();
  return c.body(null, 204);
});

posts.post("/:id/like", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const postId = integerId(c.req.param("id"));
  if (!postId) return c.text("Invalid post ID.", 400);
  const post = await c.env.DB.prepare(
    "SELECT PostId FROM Posts WHERE PostId = ? AND IsHidden = 0",
  ).bind(postId).first();
  if (!post) return c.text("Post not found.", 404);

  const userId = authUserId(c);
  const reaction = await c.env.DB.prepare(`
    SELECT ReactionId FROM Reactions
    WHERE PostId = ? AND UserId = ? AND ReactionType = 'Like'
  `).bind(postId, userId).first<{ ReactionId: number }>();
  if (reaction) {
    await c.env.DB.prepare("DELETE FROM Reactions WHERE ReactionId = ?")
      .bind(reaction.ReactionId).run();
  } else {
    await c.env.DB.prepare(`
      INSERT OR IGNORE INTO Reactions (PostId, UserId, ReactionType, CreatedDate)
      VALUES (?, ?, 'Like', ?)
    `).bind(postId, userId, new Date().toISOString()).run();
  }

  const summary = await interactionSummary(c.env.DB, postId, userId);
  return c.json(summary);
});

posts.post("/:id/comments", async (c) => {
  const accountError = await writableAccountError(c);
  if (accountError) return accountError;
  const postId = integerId(c.req.param("id"));
  if (!postId) return c.text("Invalid post ID.", 400);
  const body = await jsonBody<unknown>(c);
  const content = normalizeString(body);
  if (!content || content.length > 500) return c.text("A comment must be between 1 and 500 characters.", 400);
  const post = await c.env.DB.prepare(
    "SELECT PostId FROM Posts WHERE PostId = ? AND IsHidden = 0",
  ).bind(postId).first();
  if (!post) return c.text("Post not found.", 404);

  const userId = authUserId(c);
  if (!isAdmin(c)) {
    const count = await c.env.DB.prepare(
      "SELECT COUNT(*) AS Count FROM Comments WHERE PostId = ? AND UserId = ?",
    ).bind(postId, userId).first<{ Count: number }>();
    if ((count?.Count ?? 0) >= 5) return c.text("You can add up to five comments per post.", 409);
  }

  const createdDate = new Date().toISOString();
  const inserted = await c.env.DB.prepare(`
    INSERT INTO Comments (PostId, UserId, Content, CreatedDate) VALUES (?, ?, ?, ?)
  `).bind(postId, userId, content, createdDate).run();
  const comment: CommentRow = {
    CommentId: Number(inserted.meta.last_row_id),
    PostId: postId,
    UserId: userId,
    Content: content,
    CreatedDate: createdDate,
  };
  const author = await c.env.DB.prepare("SELECT DisplayName FROM Users WHERE UserId = ?")
    .bind(userId).first<{ DisplayName: string }>();
  return c.json({
    comment: commentResponse(comment),
    authorDisplayName: author?.DisplayName ?? "Unknown user",
  });
});

posts.post("/summaries", async (c) => {
  const body = await jsonBody<unknown>(c);
  if (!Array.isArray(body)) return c.text("Post IDs are required.", 400);
  const ids = [...new Set(body.filter((value): value is number =>
    typeof value === "number" && Number.isSafeInteger(value) && value > 0))].slice(0, 100);
  if (ids.length === 0) return c.json({});

  const placeholders = ids.map(() => "?").join(", ");
  const userId = authUserId(c);
  const result = await c.env.DB.prepare(`
    SELECT
      p.PostId,
      (SELECT COUNT(*) FROM Reactions r WHERE r.PostId = p.PostId AND r.ReactionType = 'Like') AS LikeCount,
      (SELECT COUNT(*) FROM Comments cm WHERE cm.PostId = p.PostId) AS CommentCount,
      EXISTS(
        SELECT 1 FROM Reactions ur
        WHERE ur.PostId = p.PostId AND ur.UserId = ? AND ur.ReactionType = 'Like'
      ) AS IsLikedByCurrentUser
    FROM Posts p
    WHERE p.PostId IN (${placeholders})
  `).bind(userId, ...ids).all<{
    PostId: number;
    LikeCount: number;
    CommentCount: number;
    IsLikedByCurrentUser: number;
  }>();

  const response: Record<string, unknown> = {};
  for (const row of result.results) {
    response[String(row.PostId)] = {
      postId: row.PostId,
      likeCount: row.LikeCount,
      commentCount: row.CommentCount,
      isLikedByCurrentUser: Boolean(row.IsLikedByCurrentUser),
    };
  }
  return c.json(response);
});

async function interactionSummary(db: D1Database, postId: number, userId: number) {
  const row = await db.prepare(`
    SELECT
      (SELECT COUNT(*) FROM Reactions WHERE PostId = ? AND ReactionType = 'Like') AS LikeCount,
      (SELECT COUNT(*) FROM Comments WHERE PostId = ?) AS CommentCount,
      EXISTS(
        SELECT 1 FROM Reactions
        WHERE PostId = ? AND UserId = ? AND ReactionType = 'Like'
      ) AS IsLikedByCurrentUser
  `).bind(postId, postId, postId, userId).first<{
    LikeCount: number;
    CommentCount: number;
    IsLikedByCurrentUser: number;
  }>();
  return {
    postId,
    likeCount: row?.LikeCount ?? 0,
    commentCount: row?.CommentCount ?? 0,
    isLikedByCurrentUser: Boolean(row?.IsLikedByCurrentUser),
  };
}

export default posts;
