## 🎯 Sprint 1 Goal

Deliver a functional, secure, and role-guarded .NET MAUI CampusPulse application featuring an integrated ASP.NET Core API backend, SQLite database persistence, interactive campus posts and event management, and administrative moderation controls.

> **Cloudflare deployment:** A Cloudflare Worker + D1 replacement API is
> available in `CampusPulse.Worker`. Follow [CLOUDFLARE_SETUP.md](CLOUDFLARE_SETUP.md)
> to create the D1 database, add the signing secret, deploy the Worker, and
> connect MAUI release builds.

---

### 📋 Core Objectives & Task Ownership

* **User Management, API Backend & System Security (Lead: Seanoa)**
  * Design and deploy the CampusPulse.API ASP.NET Core Web API service to handle backend business logic, authentication, and REST endpoints.
  * Implement centralized SQLite database persistence managed via Entity Framework Core (db.Database.EnsureCreated()).
  * Enforce role-based navigation guards in AppShell.xaml.cs to block non-admin users from administrative routes.
  * Secure credential handling using SHA-256 cryptographic password hashing prior to database insertion.

* **Campus Feed & Posts (Lead: Alex)**
  * Enable dynamic feed rendering on FeedPage integrated with API endpoints.
  * Deliver post creation, comment persistence, and reaction workflows on CreatePostPage.

* **Events & Moderation (Lead: Joshua)**
  * Implement event listings, dynamic capacity tracking, and duplicate-proof user registration.
  * Provide administrative review, approval, and content removal tools on AdminModerationPage.

---

## 🔄 Change Requests & System Refinements

* **CR-01: Client-Server Architecture Migration**
  * Migrated the application from standalone local SQLite storage to a client-server architecture utilizing an ASP.NET Core API backend (CampusPulse.API).
* **CR-02: Automatic Database Schema Initialization**
  * Bypassed manual EF Core migrations by implementing db.Database.EnsureCreated() within Program.cs on API startup to ensure seamless table generation.
* **CR-03: Dependency Injection & Navigation Fixes**
  * Resolved InvalidOperationException navigation crashes by explicitly registering EventDetailPage and EventDetailViewModel transient dependencies in MauiProgram.cs.
* **CR-04: CollectionView Recycling & Feed Stability**
  * Addressed UI thread crashes when typing comments by setting SelectionMode="None" in FeedPage.xaml and adding proper async/await handling in FeedViewModel.cs.

---

## 🛠️ Definition of Done (DoD)

1. **Acceptance Criteria**: All acceptance criteria for User Stories US-01 through US-05 and System Requirements are verified.
2. **Automated Testing**: 100% pass rate achieved across the full 28/28 automated test suite via dotnet test CampusPulse.Tests/CampusPulse.Tests.csproj.
3. **Build & API Stability**: Application and API backend build cleanly on Windows Desktop and Android API Level 34+ without compilation errors or cached file conflicts.
4. **Traceability**: All pull requests are merged into Testing and main using descriptive feature commits (e.g., feat(auth): add sqlite session persistence #US-01).
