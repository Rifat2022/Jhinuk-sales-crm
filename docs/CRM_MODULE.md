# Sales CRM module

## Daily flow for a moderator
1. **My Tasks** shows overdue, today's and upcoming follow-ups. Tap **Call** / **WhatsApp**, then **✓ Done**.
2. "Done" opens **Log activity**: type (call, WhatsApp, meeting…), outcome (spoke, no answer, interested…), notes,
   optional **new status** (e.g. Prospect → High priority) and optional **next follow-up** — all saved together.
3. The lead's timeline keeps every call, status change and assignment.

## Statuses and sources
Seeded statuses (with Bangla names): New, Has spoken, Prospect, High prospect, Priority, High priority, Hold,
Pause, Client (won), Lost and Junk (closed). Sources: Facebook, Instagram, Google, TikTok, WhatsApp, Website,
Reference, Walk-in / Event, Other. Edit them in **CRM Setup** (colour, order, default, won/closed flags).

## Leads
Name, business/page name, page link, website, mobile, WhatsApp, e-mail, address, city, category, followers, likes,
posts, rating, estimated value, tags, notes, source, status, owner. New leads are checked for duplicates by
normalized phone, page link and e-mail (`Crm.BlockDuplicates`). With `Crm.AutoAssignRoundRobin` new and imported
leads go to the active moderator with the fewest open leads.

## Import from Apify
1. Admin → Settings → Apify: paste the Apify API token (stored masked).
2. CRM → Import → Apify: choose a preset (Facebook pages, Instagram profiles, Google Maps places, TikTok profiles,
   or generic), then either **Run actor** (input JSON pre-filled), import a **Dataset** ID or a finished **Run**.
3. Running imports are checked every 30 s; when done you get a notification with created/duplicate counts.
Excel/CSV upload uses the same mapper; English and Bangla column headers are recognised.

## Views
Dashboard (KPIs, trend chart, by source, by status, leaderboard), Leads (filters, bulk assign/status/delete,
export), Pipeline (kanban, drag to change status), Calendar (month view, Sat–Fri week), My Tasks.
