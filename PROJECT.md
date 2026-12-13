# ExamSlot 2.0
## Project report and demonstration guide

The project addresses three questions. Can a student take every exam without time conflicts? Is the chosen seat available for the whole exam? What happens when two people select the last seat? Students choose individual slots and the portal checks for clashes. A database transaction makes the final booking decision.

### Scope and contributions

The uploaded team project combined a React student portal, a Windows Forms administration client and an ASP.NET Core authentication API. The integration branch adds PostgreSQL persistence, scheduling checks, web administration, notifications, tests and Docker configuration. The web interface reuses the original campus image, typography, burgundy palette and motion styles. Use Git history for individual authorship. The archive alone does not identify which member wrote each original module.

### Components and use cases

```mermaid
flowchart LR
 Student -->|Choose courses and seats| Web[React portal]
 Student -->|Request changes| Web
 Officer -->|Manage catalog and review queue| Web
 Officer -->|Review pending requests| Desktop[Windows Forms]
 Web -->|JWT| API[ASP.NET Core]
 Desktop -->|JWT| API
 API -->|Dapper and Npgsql| DB[(PostgreSQL)]
 API -. Optional account codes .-> SMTP
```

### Database relationships

```mermaid
erDiagram
 USERS ||--o| SCHEDULES : saves
 USERS ||--o{ REQUESTS : submits
 USERS ||--o{ NOTICES : receives
 USERS ||--o| WAITLIST : joins
 USERS ||--o{ ACCOUNT_TOKENS : requests
 USERS { text email PK
 text student_id UK
 text role
 int auth_version }
 SCHEDULES { text email PK
 int version
 jsonb payload }
 REQUESTS { bigint id PK
 text email FK
 jsonb details
 text status }
 WAITLIST { bigint ticket PK
 text email UK }
 NOTICES { bigint id PK
 text recipient FK
 boolean seen }
 ACCOUNT_TOKENS { text email FK
 text purpose
 timestamptz expires }
 CATALOG { int id PK
 int revision
 jsonb data }
 AUDIT { bigint id PK
 text actor
 text action }
```

The catalog is a single versioned document. Schedules retain snapshots of course choices and seat numbers in JSONB. The API validates IDs and availability on final confirmation. This keeps the demo compact but makes large cross-student queries more expensive. A larger deployment should use normalized reservation records and database constraints on hall, seat and time ranges.

### Booking flow

```mermaid
sequenceDiagram
 participant S as Student
 participant P as Student portal
 participant A as API
 participant D as PostgreSQL
 S->>P: Select slots
 P-->>S: Display conflicts
 S->>A: Confirm sheet with current version
 A->>D: Begin transaction and serialize writers
 A->>D: Read current catalog and locked seats
 alt Stale version or clash
 A-->>S: Reject and explain
 else Seats available
 A->>D: Store seats, new reference and notification
 A-->>S: Return confirmed sheet
 else Waiting list requested
 A->>D: Save unlocked sheet and queue ticket
 A-->>S: Wait for a complete allocation
 else Seat unavailable
 A-->>S: Choose a different seat
 end
```

### Algorithm walkthrough

For two-hour exams, 09:00 and 10:00 overlap because the starts differ by 60 minutes. A start at 11:00 is valid against 09:00. Different dates never clash. Suppose seat 9 is occupied from 09:00 to 11:00. A booking at 10:30 cannot use it, even though the start times differ. A booking at 11:00 can.

| Technique | Use | Cost |
|---|---|---|
| Pairwise interval checks | Reject overlapping exams on a sheet with n courses | O(n²) time |
| Hash set | Track seats used by overlapping bookings | Expected O(1) lookup after scanning bookings |
| Sorted end-time queue | Validate a hall's peak occupancy against catalog changes | O(b log b) with b bookings, then a linear scan |
| FIFO | Process the oldest pending change request | Indexed database order with transactional review |
| Oldest eligible first | Promote a waiting student only if all their exams fit | Scans tickets in order and rechecks current bookings |


### Five-minute demonstration

1. Open a student session and an administrator session in separate browser profiles. Use synthetic accounts.
2. Register a student. Show the registration alert in the exam office and select a branch in the student portal.
3. Open Branch & Slots and choose a time for each course. Resolve overlaps.
4. Confirm each choice, lock the sheet and use Print to save a PDF.
5. Open Management and select Verify card under Administrator. Enter the reference from the printed sheet. Compare the student ID, halls and seat numbers.
6. Submit a change request. Review the oldest request first. Approval releases the entire sheet. Check the old reference again and reload the student view.
7. Show the admin activity list and a targeted announcement. Explain the short polling intervals.

### Verification record

The .NET 10 backend and Vite production frontend built successfully. An isolated PostgreSQL test run passed 55 counted HTTP checks plus schedule and competing-seat assertions. The test gave each hall one seat. Two simultaneous submissions resulted in one success and one rejection. On release the waiting student received the seats. A reused reset code was rejected and the former session lost access. The test also checked scheduled announcement visibility and deadline enforcement.

Chromium tests exercised registration, admin login, branch selection, notifications, a targeted announcement, read status, manual slot selection, confirmation, printing and reference lookup. The QR destination was tested by opening the printed reference URL. Physical scanning, external SMTP, the Windows runtime, a complete Docker Compose startup and public hosting were not tested. The original login page references missing stanford.jpg and heading-fill.svg assets and uses fallback visuals.

### Viva questions

**Why check availability twice?** Another booking can commit after the browser reads a seat map. The server must recheck inside the transaction.

**Why both a version and a lock?** A version prevents one tab overwriting another tab's newer draft. The shared transaction lock protects capacity across different students.

**Why can the waiting list skip a ticket?** A student may need seats in several halls. Skipping an infeasible ticket allows a later compatible sheet to finish. A repeatedly blocked student can wait indefinitely.

**What does the QR code prove?** It links to a reference lookup. Only an authenticated administrator can retrieve the current record. Staff must compare the printed details with that record. A copied QR image alone proves no identity.

**What is the main scaling limit?** The shared write lock serializes bookings, the office reads entire lists, and clients poll every few seconds. Per-slot locking, pagination and incremental updates would help at higher volumes.

### Before real use

Use synthetic data for the class demo. Rotate previously exposed credentials, restrict access, add abuse protection and backups, verify retention requirements and configure an approved mail service. The catalog currently assumes one shared cohort, two-hour exams and local wall-clock times. Approval unlocks an entire timetable. An emergency change uses the existing review queue and announcements. There is no automatic department-wide rescheduling or student photograph verification.


### Three-page revision

The administrator and student screens share the same horizontal navigation hook, campus image and GhostType animation. The admin header shows three tabs and a sliding progress line. In Chromium, a new registration appeared in the admin session. The admin opened the student record, deferred a request, declined it with remarks, and accepted a second request. Both decisions reached the student. Mouse wheel, arrow keys, tabs and emulated mobile swipes were checked. The original student form sent non-ASCII separators in slot descriptions. A regression assertion checks that they survive database storage.
