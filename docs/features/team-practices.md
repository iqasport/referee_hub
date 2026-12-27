# Team practices

Team managers can schedule a practice or a weekly series of up to 52 occurrences.
The scheduling form groups practice details, date and time, and repeat settings.
Weekly repeats show an end-date field; leave repeats off for a single practice.
Start times use 24-hour entry (`HH:mm`). Date pickers use the user's browser
regional format, while dates are submitted to the API as `yyyy-MM-dd`.
Practice cards appear after tournaments in the Events list, in a compact grid
with five practices per page; Calendar view includes the full
filtered schedule. Practice cards keep response and reminder buttons visible,
with editing, guest invitations and cancellation under "Manage
practice". Search and filter changes reset practice pagination.
Each practice shows its time zone. Weekly scheduling preserves local start time
across daylight-saving changes: nonexistent times move forward by the clock
change, and ambiguous times use the earlier instant.

Team members and managers can see their team's practices. A manager can add an
existing Hub user as a guest to an individual practice; the guest cannot see
other practices unless separately invited. Participants can respond Yes, No or
Maybe. Each card shows Going, Maybe and Not going counts based on current
participants, excluding responses from people who no longer have access.
Zero-count badges are hidden. The selected response button indicates the user's
answer without repeating text beside "Going?".
Managers and team members can open "Attendance details" directly on the card
to see names grouped by response, including people who have not answered yet.
The groups start with Yes, then Maybe, No and Not answered, with a count for each.
Empty groups are hidden; if there are no participants, one empty-state message is shown.
Guests are labeled in the list. The details panel scrolls for large teams.
Only the chosen response button is colored: Yes green, No red and Maybe yellow.
Invited guests see only counts, not attendee names; this restriction is enforced
by the API. Counts refresh after a response or guest invitation changes.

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

The editing and scheduling dialogs share a form shell and date/time controls,
keeping their grouped fields, bordered controls and sticky footer consistent.
Managers choose one occurrence, this and later
occurrences, or all non-cancelled occurrences in that series (including earlier
and past dates). Series edits preserve the existing gaps between local practice
dates relative to the selected occurrence, as well as each occurrence's responses
and guest invitations. Cancelled occurrences and other series are unchanged.
The API keeps `includeFuture` for this-and-later edits and adds `includeAll` for
the entire series; setting both flags is invalid.

Participants can choose no reminder or a reminder 1 hour, 24 hours, or 1 week
before a practice, delivered in-app, by email, or both. The reminder job checks
current access and cancellation before delivery and retries failures while the
practice is still upcoming. Rescheduling resets reminder delivery and archives
outdated in-app reminders. Email delivery is at least once: a worker failure
after an email is sent but before its delivery is recorded can cause a duplicate.
