## 🎯 Sprint 1 Goal

Deliver a functional, secure, and role-guarded .NET MAUI CampusPulse application featuring local SQLite user session persistence, interactive campus posts and event management, and administrative moderation controls.

---

### 📋 Core Objectives & Task Ownership

* **User Management & Security (Lead: User)**
  * Implement persistent user registration and login using local SQLite storage.
  * Enforce role-based navigation guards in `AppShell.xaml.cs` to block non-admin users from administrative routes.
  * Secure credential handling to prevent password exposure and SQL injection risks.

* **Campus Feed & Posts (Lead: Alex)**
  * Enable dynamic feed rendering on `FeedPage`.
  * Deliver post creation and submission workflows on `CreatePostPage`.

* **Events & Moderation (Lead: Joshua)**
  * Implement event listings and duplicate-proof user registration.
  * Provide administrative review, approval, and content removal tools on `AdminModerationPage`.

---

## 🛠️ Definition of Done (DoD)

1. **Acceptance Criteria**: All acceptance criteria for User Stories `US-01` through `US-05` are verified.
2. **Build Stability**: Application builds cleanly on Windows without duplicate compiler errors (`CS0111`) or cached file conflicts.
3. **Traceability**: All pull requests are merged into `main` using descriptive feature commits (e.g., `feat(auth): add sqlite session persistence #US-01`).
