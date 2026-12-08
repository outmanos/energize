---
id: 18
title: Remember collapsed state of meal groups
status: open
area: meals
platform: windows
opened: 2026-12-08
priority: medium
---
Meal groups currently start expanded and collapse state is held only in memory. Persist each group's collapsed state so it survives page reloads, date changes and app restarts. Use a stable identity, such as the saved meal template id or a stored group id, not a temporary order key.

## Done when

Collapse or expand several meal groups, restart the app, and the same groups keep their state. New unsaved groups have a sensible default.
