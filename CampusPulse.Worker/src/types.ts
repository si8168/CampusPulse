export interface Bindings {
  DB: D1Database;
  JWT_SECRET: string;
  JWT_ISSUER: string;
  JWT_AUDIENCE: string;
  ACCESS_TOKEN_TTL_SECONDS: string;
}

export interface AuthClaims {
  iss: string;
  aud: string;
  sub: string;
  role: "Student" | "Admin";
  iat: number;
  exp: number;
}

export interface AppVariables {
  auth: AuthClaims;
}

export interface AppEnv {
  Bindings: Bindings;
  Variables: AppVariables;
}

export interface UserRow {
  UserId: number;
  DisplayName: string;
  Email: string;
  PasswordHash: string;
  Role: "Student" | "Admin";
  IsActive: number;
  IsRestricted: number;
  CreatedDate: string;
}

export interface PostRow {
  PostId: number;
  SeedKey: string | null;
  UserId: number;
  Title: string;
  Content: string;
  CategoryId: number;
  Category: string;
  CreatedDate: string;
  UpdatedDate: string;
  IsHidden: number;
  AuthorId: number;
  AuthorName: string;
  IsFlagged: number;
}

export interface CommentRow {
  CommentId: number;
  PostId: number;
  UserId: number;
  Content: string;
  CreatedDate: string;
}

export interface EventRow {
  EventId: number;
  Title: string;
  Description: string;
  Location: string;
  EventDate: string;
  CreatedByUserId: number;
  CreatedDate: string;
}

export interface EventRegistrationRow {
  RegistrationId: number;
  EventId: number;
  UserId: number;
  RegistrationDate: string;
}

export interface CategoryRow {
  CategoryId: number;
  Name: string;
}

export interface ReportRow {
  ReportId: number;
  ReportedByUserId: number;
  TargetType: "Post" | "Comment" | "User";
  TargetId: number;
  Reason: string;
  Status: "Pending" | "Resolved" | "Dismissed";
  CreatedDate: string;
}
