---
id: 23
title: Roll Today over at midnight with configurable day start
status: open
area: tracking
platform: windows
opened: 2026-12-08
priority: high
---
Today is currently initialized once with DateTime.Today and is not refreshed while the app stays open in the tray. If the app remains idle past the day boundary, the visible selected date should move to the new today automatically when the user returns.

Add a configurable day start time in Settings for people who eat late. The default is midnight. A tracked timestamp should use the configured day boundary consistently, so 01:00 with a 04:00 start still belongs to the previous day.

Do not change the page if the user intentionally selected another date.

## Done when

With the app minimized to the tray across the configured day start, reopening Today shows the new day. A non-midnight start setting changes both the rollover and the date used for new tracked entries, and user-selected historical dates are preserved.
