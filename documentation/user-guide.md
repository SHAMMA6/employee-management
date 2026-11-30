# User guide

The application has two roles. **Administrators** manage employees and review attendance; **employees** check in and
out and see their own records. An administrator who is linked to an employee profile also sees **My workspace** and can
check in like any employee.

The layout adapts to the screen: on desktop a side menu and wide tables, on phones a collapsible menu (☰) and cards.
The sun/moon button switches between light and dark themes.

## Signing in

![Sign-in page](screenshots/login.png)

- Sign in with your **employee number** (e.g. `EMP-00012`) or your **email**, and your password.
- Accounts created by an administrator start with a **temporary password**. You are asked to choose a new one before you
  can do anything else (at least 8 characters with upper- and lower-case letters, a digit and a symbol).
- After 5 wrong passwords the account is locked for 15 minutes. An inactive account sees
  "Your account is inactive. Please contact the administrator."
- Your session stays signed in across page reloads and ends when you choose **Sign out** in the user menu (top right).

## Administrator

### Dashboard

![Admin dashboard](screenshots/admin-dashboard.png)

The six key figures from the specification, for the business date in the business time zone: active employees,
checked in today, not checked in today, late arrivals today, attendance records this week and average weekly working
hours (hover the ⓘ to see exactly how it is calculated). **Missing check-outs** in the last 7 days are shown too. The chart
shows attendance records, late arrivals and worked hours for the last six weeks, and **Today** lists the first employees
of today's board with their status.

### Employees

![Employee list](screenshots/admin-employees.png)

- **Search** by name, employee number, email, phone or an exact National ID; filter by **status** and **role**; click a
  column header to **sort**; change pages and page size at the bottom. The page, sort and filters are kept in the address,
  so the browser's Back button returns to the same view.
- National IDs are always **masked** (`••••••••1234`) in lists and details.
- The **⋮** menu on each row offers **View details**, **Edit**, **Deactivate / Activate**, **Reset password** and
  **Delete**. You cannot delete or deactivate your own account, and the last active administrator is protected.

On a phone the list becomes cards with the same actions:

<img src="screenshots/admin-employees-mobile.png" alt="Employee list on a phone" width="320">

#### Adding or editing an employee

![Employee form with validation messages](screenshots/admin-employee-form.png)

- Required: first and last name (2–50 letters; Arabic and other scripts are welcome, with spaces, apostrophes, hyphens
  and dots), email, phone number (local `050 123 4567` or international `+971 50 123 4567`), National ID (5–20 letters
  or digits; spaces and hyphens are ignored), date of birth (the employee must be 18–100; the age is calculated, never
  typed) and role.
- Mistakes are shown under the field as you type; problems only the server can detect (for example a National ID or
  email that already exists) appear under the same field after saving.
- When you create an employee, a **temporary password** is shown **once**. Copy it and give it to the employee securely;
  they must change it at first sign-in.
- If someone else changed the same employee while you were editing, you are told so and can **Reload latest**.
- Leaving the form with unsaved changes asks for confirmation.

#### Employee details

![Employee details](screenshots/admin-employee-details.png)

Profile (with the calculated age and masked National ID), account information, the **signature** (upload a PNG or JPEG
up to 1 MB, replace or remove it) and the most recent attendance with a link to the full history.

#### Deleting an employee

![Delete confirmation](screenshots/admin-delete-confirmation.png)

Deleting always asks for confirmation and explains the consequences: the employee disappears from every list and can no
longer sign in, while attendance records and the audit trail are kept. If the person may come back, **Deactivate**
instead (reversible). Every deletion is recorded in the audit log.

### Attendance

**Daily board** — every active employee with today's status (On time, Late, Not checked in, Absent, Day off). Pick another
date, filter by status, or search for an employee.

![Daily board](screenshots/admin-attendance-today.png)

**History & export** — all attendance records for a date range, filtered by employee and status, sortable and paged.
Late arrivals, **missing check-outs** and corrected records are flagged. **Export CSV** or **Export Excel** downloads
exactly the filtered rows (up to one year). The **✎** button opens the **correction** dialog: change the check-in and
check-out times and give a reason; the worked time and status are recalculated and the change is audited.

![Attendance history](screenshots/admin-attendance-history.png)

**Weekly summary** — worked time, days present, late arrivals and missing check-outs per employee for any week (use the
arrows or pick a date).

### Audit log

![Audit log](screenshots/admin-audit-log.png)

Every sensitive change: employee created, updated, deleted, activated or deactivated, role changed, password reset,
signature changed or removed, and attendance corrected — with who did it, when, and from which IP address. Expand an
entry to see each changed field **before → after**. National IDs are masked here too.

### Demo tools (Development and Docker demo only)

The user menu has **Demo tools** to set the server's business time (for example 08:00 or 09:15) so check-in can be shown
at any hour. A banner shows while the simulated clock is active; **Reset to real time** turns it off.

## Employee

### My dashboard

![Employee dashboard](screenshots/employee-dashboard.png)

- The clock shows the **server's time in the business time zone**, so it is correct whatever your device's clock says.
- The chip shows whether check-in is open ("Open until 9:00 AM", "Opens at 7:30 AM" or "Closed") with a countdown.
- **Check in** is always available; the server decides. Its answer is shown in the card exactly as sent, e.g.
  "Checked in successfully at 8:02 AM.", "You have already checked in today." or
  "Check-in is allowed only between 7:30 AM and 9:00 AM." Check-ins after 8:30 AM are marked **Late**.
- After checking in, use **Check out** when you finish; the card shows the time worked so far.
- **This week** shows your worked time against the weekly target, days present, late arrivals, missing check-outs and a
  line per day.

<img src="screenshots/employee-dashboard-mobile.png" alt="Employee dashboard on a phone" width="320">

### My attendance

<img src="screenshots/employee-attendance-mobile.png" alt="Weekly attendance on a phone" width="320">

Move between weeks with the arrows to see each day's status, check-in and check-out times and worked time, plus the
week's total. Days without a check-out count as 0 hours until an administrator corrects them.

### My profile and signature

![Profile](screenshots/employee-profile.png)

Your name, employee number, email, phone, masked National ID, date of birth and age. These details are protected: ask
an administrator if something needs to change.

If you have no signature yet, add one:

- **Upload**: drag a PNG or JPEG (up to 1 MB) onto the box or choose a file; check the preview, then **Save signature**.
- **Draw**: sign with a mouse, pen or finger; **Undo** removes the last stroke, **Clear** starts over.

<img src="screenshots/employee-signature-draw-mobile.png" alt="Drawing a signature on a phone" width="320">

Once a signature is on file, only an administrator can change it.
