import type {
  CategoryRow,
  CommentRow,
  EventRegistrationRow,
  EventRow,
  PostRow,
  ReportRow,
  UserRow,
} from "../types";

export function userResponse(row: UserRow, includeEmail = true) {
  return {
    userId: row.UserId,
    displayName: row.DisplayName,
    email: includeEmail ? row.Email : "",
    role: row.Role,
    isActive: Boolean(row.IsActive),
    isRestricted: Boolean(row.IsRestricted),
    createdDate: row.CreatedDate,
  };
}

export function postResponse(row: PostRow) {
  return {
    postId: row.PostId,
    seedKey: row.SeedKey,
    userId: row.UserId,
    title: row.Title,
    content: row.Content,
    categoryId: row.CategoryId,
    category: row.Category,
    createdDate: row.CreatedDate,
    updatedDate: row.UpdatedDate,
    isHidden: Boolean(row.IsHidden),
    authorId: row.AuthorId,
    authorName: row.AuthorName,
    isFlagged: Boolean(row.IsFlagged),
  };
}

export function commentResponse(row: CommentRow) {
  return {
    commentId: row.CommentId,
    postId: row.PostId,
    userId: row.UserId,
    content: row.Content,
    createdDate: row.CreatedDate,
  };
}

export function eventResponse(row: EventRow) {
  return {
    eventId: row.EventId,
    title: row.Title,
    description: row.Description,
    location: row.Location,
    eventDate: row.EventDate,
    createdByUserId: row.CreatedByUserId,
    createdDate: row.CreatedDate,
  };
}

export function eventRegistrationResponse(row: EventRegistrationRow) {
  return {
    registrationId: row.RegistrationId,
    eventId: row.EventId,
    userId: row.UserId,
    registrationDate: row.RegistrationDate,
  };
}

export function categoryResponse(row: CategoryRow) {
  return { categoryId: row.CategoryId, name: row.Name };
}

export function reportResponse(row: ReportRow) {
  return {
    reportId: row.ReportId,
    reportedByUserId: row.ReportedByUserId,
    targetType: row.TargetType,
    targetId: row.TargetId,
    reason: row.Reason,
    status: row.Status,
    createdDate: row.CreatedDate,
  };
}
