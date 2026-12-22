# ExamSlot 2.0
## Project report and demonstration guide

Students choose individual slots and the portal checks for clashes. A database transaction makes the final booking decision.

### Scope and contributions

The project combines a React student portal, a Windows Forms administration client and an ASP.NET Core authentication API. The application provides PostgreSQL persistence, scheduling checks, web administration, notifications, tests and Docker configuration. The web interface reuses the original campus image, typography, burgundy palette and motion styles. Use Git history for individual authorship. The archive alone does not identify which member wrote each original module.

### Components and use cases

```mermaid
flowchart LR
 Student -->|Choose exam slots| Web[React portal]
 Student -->|Request changes| Web
 Officer -->|Manage catalog and review queue| Web
 Officer -->|Manage branches, courses and requests| Desktop[Windows Forms]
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
 A-->>S: Choose a different time or hall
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

The Windows Forms project cross-compiled for .NET 10. A separate console test exercised its data classes against the API, including conflicting edits and approval order. Visual testing of the Windows interface requires Windows.
