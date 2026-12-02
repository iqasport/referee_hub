# Team practices

Team managers can schedule a practice or a weekly series of up to 52 occurrences.
The scheduling form groups practice details, date and time, and repeat settings.
Weekly repeats show an end-date field; leave repeats off for a single practice.
Start times use 24-hour entry (`HH:mm`). Date pickers use the user's browser
regional format, while dates are submitted to the API as `yyyy-MM-dd`.
Practice cards appear after tournaments in the Events list, in a compact grid
with five practices per page; Calendar view includes the full
filtered schedule. Practice cards keep response and reminder buttons visible,
with editing, attendance, guest invitations and cancellation under "Manage
practice". Search and filter changes reset practice pagination.
Each practice shows its time zone. Weekly scheduling preserves local start time
across daylight-saving changes: nonexistent times move forward by the clock
change, and ambiguous times use the earlier instant.

Team members and managers can see their team's practices. A manager can add an
existing Hub user as a guest to an individual practice; the guest cannot see
other practices unless separately invited. Participants can respond Yes, No or
Maybe, and managers can view attendance.

Managers can also create a shareable invitation link under "Manage practice".
Anyone holding it can sign in or create a Hub account and explicitly join that
one practice as a guest. Reusing the link does not create duplicate invitations.
Links expire at the practice's original start time, and stop accepting guests
if the practice is cancelled, has already started, or the issuing manager loses
access. Rescheduling later does not extend existing links; create a fresh one.
The link does not grant team membership or access to other occurrences.
Treat it as private: anyone you share it with can forward it.

Managers can cancel one occurrence or the selected occurrence and all later
occurrences in the same series. Canceled practices are hidden and cannot receive
new responses or invitations; existing responses and guest records are retained.

Managers can edit one occurrence or the selected occurrence and later
occurrences. Series edits preserve the existing gaps between local practice
dates, as well as each occurrence's responses and guest invitations.

Participants can choose no reminder or a reminder 1 hour, 24 hours, or 1 week
before a practice, delivered in-app, by email, or both. The reminder job checks
current access and cancellation before delivery and retries failures while the
practice is still upcoming. Rescheduling resets reminder delivery and archives
outdated in-app reminders. Email delivery is at least once: a worker failure
after an email is sent but before its delivery is recorded can cause a duplicate.
