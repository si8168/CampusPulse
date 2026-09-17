PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Users (
    UserId INTEGER PRIMARY KEY AUTOINCREMENT,
    DisplayName TEXT NOT NULL CHECK (length(DisplayName) BETWEEN 1 AND 100),
    Email TEXT NOT NULL COLLATE NOCASE CHECK (length(Email) BETWEEN 3 AND 254),
    PasswordHash TEXT NOT NULL,
    Role TEXT NOT NULL DEFAULT 'Student' CHECK (Role IN ('Student', 'Admin')),
    IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1)),
    IsRestricted INTEGER NOT NULL DEFAULT 0 CHECK (IsRestricted IN (0, 1)),
    CreatedDate TEXT NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_Users_Email ON Users(Email COLLATE NOCASE);

CREATE TABLE IF NOT EXISTS Categories (
    CategoryId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL COLLATE NOCASE CHECK (length(Name) BETWEEN 1 AND 80)
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_Categories_Name ON Categories(Name COLLATE NOCASE);

CREATE TABLE IF NOT EXISTS Posts (
    PostId INTEGER PRIMARY KEY AUTOINCREMENT,
    SeedKey TEXT NULL,
    UserId INTEGER NOT NULL,
    Title TEXT NOT NULL CHECK (length(Title) BETWEEN 1 AND 200),
    Content TEXT NOT NULL CHECK (length(Content) BETWEEN 1 AND 10000),
    CategoryId INTEGER NOT NULL,
    Category TEXT NOT NULL DEFAULT '',
    CreatedDate TEXT NOT NULL,
    UpdatedDate TEXT NOT NULL,
    IsHidden INTEGER NOT NULL DEFAULT 0 CHECK (IsHidden IN (0, 1)),
    AuthorId INTEGER NOT NULL,
    AuthorName TEXT NOT NULL DEFAULT '',
    IsFlagged INTEGER NOT NULL DEFAULT 0 CHECK (IsFlagged IN (0, 1)),
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE,
    FOREIGN KEY (CategoryId) REFERENCES Categories(CategoryId) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_Posts_SeedKey ON Posts(SeedKey) WHERE SeedKey IS NOT NULL;
CREATE INDEX IF NOT EXISTS IX_Posts_UserId_CreatedDate ON Posts(UserId, CreatedDate DESC);
CREATE INDEX IF NOT EXISTS IX_Posts_CategoryId_CreatedDate ON Posts(CategoryId, CreatedDate DESC);
CREATE INDEX IF NOT EXISTS IX_Posts_Visibility_CreatedDate ON Posts(IsHidden, IsFlagged, CreatedDate DESC);

CREATE TABLE IF NOT EXISTS Comments (
    CommentId INTEGER PRIMARY KEY AUTOINCREMENT,
    PostId INTEGER NOT NULL,
    UserId INTEGER NOT NULL,
    Content TEXT NOT NULL CHECK (length(Content) BETWEEN 1 AND 500),
    CreatedDate TEXT NOT NULL,
    FOREIGN KEY (PostId) REFERENCES Posts(PostId) ON DELETE CASCADE,
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_Comments_PostId_CreatedDate ON Comments(PostId, CreatedDate);
CREATE INDEX IF NOT EXISTS IX_Comments_UserId ON Comments(UserId);

CREATE TABLE IF NOT EXISTS Reactions (
    ReactionId INTEGER PRIMARY KEY AUTOINCREMENT,
    PostId INTEGER NOT NULL,
    UserId INTEGER NOT NULL,
    ReactionType TEXT NOT NULL DEFAULT 'Like',
    CreatedDate TEXT NOT NULL,
    FOREIGN KEY (PostId) REFERENCES Posts(PostId) ON DELETE CASCADE,
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_Reactions_Post_User_Type
    ON Reactions(PostId, UserId, ReactionType);
CREATE INDEX IF NOT EXISTS IX_Reactions_UserId ON Reactions(UserId);

CREATE TABLE IF NOT EXISTS Events (
    EventId INTEGER PRIMARY KEY AUTOINCREMENT,
    Title TEXT NOT NULL CHECK (length(Title) BETWEEN 1 AND 200),
    Description TEXT NOT NULL CHECK (length(Description) <= 10000),
    Location TEXT NOT NULL CHECK (length(Location) BETWEEN 1 AND 300),
    EventDate TEXT NOT NULL,
    CreatedByUserId INTEGER NOT NULL,
    CreatedDate TEXT NOT NULL,
    FOREIGN KEY (CreatedByUserId) REFERENCES Users(UserId) ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS IX_Events_EventDate ON Events(EventDate);

CREATE TABLE IF NOT EXISTS EventRegistrations (
    RegistrationId INTEGER PRIMARY KEY AUTOINCREMENT,
    EventId INTEGER NOT NULL,
    UserId INTEGER NOT NULL,
    RegistrationDate TEXT NOT NULL,
    FOREIGN KEY (EventId) REFERENCES Events(EventId) ON DELETE CASCADE,
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_EventRegistrations_Event_User
    ON EventRegistrations(EventId, UserId);
CREATE INDEX IF NOT EXISTS IX_EventRegistrations_UserId ON EventRegistrations(UserId);

CREATE TABLE IF NOT EXISTS UserInterests (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId INTEGER NOT NULL,
    CategoryId INTEGER NOT NULL,
    CreatedDate TEXT NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE,
    FOREIGN KEY (CategoryId) REFERENCES Categories(CategoryId) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS UX_UserInterests_User_Category
    ON UserInterests(UserId, CategoryId);

CREATE TABLE IF NOT EXISTS Reports (
    ReportId INTEGER PRIMARY KEY AUTOINCREMENT,
    ReportedByUserId INTEGER NOT NULL,
    TargetType TEXT NOT NULL CHECK (TargetType IN ('Post', 'Comment', 'User')),
    TargetId INTEGER NOT NULL,
    Reason TEXT NOT NULL CHECK (length(Reason) BETWEEN 1 AND 1000),
    Status TEXT NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Resolved', 'Dismissed')),
    CreatedDate TEXT NOT NULL,
    FOREIGN KEY (ReportedByUserId) REFERENCES Users(UserId) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_Reports_Status_CreatedDate ON Reports(Status, CreatedDate DESC);
CREATE INDEX IF NOT EXISTS IX_Reports_Target ON Reports(TargetType, TargetId);
CREATE UNIQUE INDEX IF NOT EXISTS UX_Reports_Pending_Reporter_Target
    ON Reports(ReportedByUserId, TargetType, TargetId)
    WHERE Status = 'Pending';

INSERT OR IGNORE INTO Categories (CategoryId, Name) VALUES
    (1, 'Announcements'),
    (2, 'Events'),
    (3, 'General'),
    (4, 'Clubs');
