# ExamSlot · Student and exam office

The student portal, web administrator and Windows Forms administrator share one ASP.NET Core service and a local PostgreSQL database. This is a clean working copy for an individual repository. It includes the login and student modules so you can demonstrate both ends of a change request.

## Run in VS Code on Windows x64

Open the folder containing this README. Choose **Terminal → New Terminal** and run

```shell
dotnet run --project EXAMSLOT1.0.csproj
```

Keep the terminal open. Use an ordinary Windows account. The first start needs internet access to NuGet and Maven Central. Install the [x64 .NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) if there is no .NET 10 or 11 SDK on your computer. The compiled site is included. The local profile downloads a checked copy of PostgreSQL 16. No Docker, npm or database account is needed for this launch.

Windows opens the browser and starts the desktop app. Use the administrator email and generated password printed by the server in both. If needed, open [Sign in](http://127.0.0.1:5088/login) and select **Administrator**. Open [Student registration](http://127.0.0.1:5088/signup) in a separate private window. Use fictional details.

## Register another administrator

Open [Sign in](http://127.0.0.1:5088/login), select **Switch to Administrator** and click **Sign Up**. Enter your full name, office, a new Gmail address and your own password. Paste the **Admin signup code** printed in the local VS Code terminal into **Access code**. Click **Create account**. Use your new email and password to sign in on the website or in the Windows app.

The signup code grants administrator access. Keep it private and out of Git. A new code is generated each time the local server starts. Accounts and passwords remain in the same PostgreSQL database. Student signup requires no code and cannot grant admin access.

Outside the local launch profile, admin signup is disabled by default. To enable it, set a long random secret of at least 16 characters in the server environment variable `Admin__SignupCode` or set `ADMIN_SIGNUP_CODE` when using Compose. Share it only with trusted administrators. Remove the setting and restart the server after enrollment.

## Demonstrate a change request

1. Register and sign in as a student. Select a branch, resolve any overlaps, confirm slots and lock the timetable.
2. Submit a change request. Press F5 on the Windows dashboard and open Change Requests. Use Process Next to review the oldest ticket.
3. Approve with a short reason. Refresh the student's timetable to see that editing is available. Both admin clients now show the completed decision.
4. Add a branch or course on Windows, then check the web catalog. Branch and course details survive closing the app. Course branch labels describe the department. The student exam catalog is shared across departments.
5. Close the desktop client, then use Ctrl+C to stop the server. Repeat the same launch command next time.

## Publish your own copy

Open the new project folder in VS Code. Open Source Control with Ctrl+Shift+G, choose **Publish to GitHub**, sign in and give it a new name. Choose a private repository and select all project files. If prompted, install [Git for Windows](https://git-scm.com/download/win), restart VS Code and repeat. If the folder already has Git enabled, make an initial commit and use **Publish Branch**. Verify that GitHub shows the folders frontend/src, ExamSlot.Admin, wwwroot, Properties and database. Use the whole folder to preserve both Program.cs files.

Source adapted from [the team repository](https://github.com/izzat911/examslot) at main 9c19a3e and integration-final ed59c69. The original login and student work belong to the team. This copy reorganizes the files, integrates the admin clients and supplies local startup. It contains no prior Git history, team passwords or real records. GitHub stores the code. Run the service locally for the demonstration.

## Read the source

| File | Purpose |
|---|---|
| ExamSlot.Admin/Data/AdminStore.cs | Shared desktop login, dashboard, students and request refresh |
| ExamSlot.Admin/Data/Catalog.cs | Branch, archive and course changes with revision checks |
| ExamSlot.Admin/Data/Requests.cs | Oldest pending request and approval or rejection |
| ExamSlot.Admin/Data/Clashes.cs | Pairwise slot overlap checks |
| ExamSlot.Admin/Controls | Dashboard, branches, courses and request views |
| Program.cs | Application startup, authentication and registration |
| Portal.cs | ValidLock at line 24 checks clashes. The request queue checks the oldest pending ID at line 289. |
| Booking.cs | Assign at line 27 finds available seats. Promote at line 90 retries waiting students. |
| Office.cs | Fits uses a queue of end times to check simultaneous occupancy. |
| Accounts.cs | Student import, verification and password recovery |
| Accounts.cs · RegisterAdmin | Validate the office access code and create a new administrator |
| frontend/src/Queue.jsx | Administrator portal and request decisions |
| frontend/src/Dashboard.jsx | Student booking, requests and printing |
| frontend/src/utils/scheduleUtils.js | Overlap tests and sorting |
| schema.sql | Tables, relationships, sample catalog and triggers |
| LocalDatabase.cs | Local startup and shutdown only |

The included wwwroot directory contains compiled web assets. Edit the readable React files under frontend/src. To work on the React UI with live changes, leave the server running and use Node 22 or later in a second terminal.

    cd frontend
    npm ci
    npm run dev

Use the URL printed by Vite. To rebuild the bundled site from the frontend directory, run the following command.

    npm run build -- --outDir ../wwwroot

## Troubleshooting

- If the website is running and the Windows app was closed, start it in a second terminal with `dotnet run --project ExamSlot.Admin/ExamSlot.Admin.csproj`.
- If port 5088 is busy, stop the previous ExamSlot terminal with Ctrl+C. The browser address should be http://127.0.0.1:5088/login.
- Local files live under `%LOCALAPPDATA%\ExamSlot\AdminLocal16`. Keep this folder private. The app creates its own database, separate from previous versions. To review database startup, check postgres.log there. The local admin password is in office.key. Keep it private.
- If Windows reports a missing VCRUNTIME DLL, install the [Microsoft Visual C++ x64 runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe).
- If startup stops, read the first error in the terminal. The local Windows installer tries the system tar utility and has a managed reader fallback. Development startup requires access to repo.maven.apache.org and api.nuget.org.
- The optional Docker and Supabase templates require separate credentials. Do not use real student data for the demo.

## Tests

To include administrator signup checks in the isolated test suite, set `ADMIN_SIGNUP_CODE` to the current local signup code in the test terminal. Tests cover missing and wrong codes, duplicate emails, student account protection and administrator login.

Use a fresh disposable local database only. These tests create users, make decisions and temporarily change the catalog. Provide ADMIN_EMAIL and ADMIN_PASSWORD as private environment variables and set ISOLATED_TEST to yes. Set TEST_URL and EXAMSLOT_API to the same loopback server URL. Run `node verify.mjs` first, then `dotnet run --project tests/Desktop/Check.csproj`. The second test uses the Windows client's actual data classes without opening a GUI.
