# Media Center 3.8.3 — YouTube watcher metadata repair

- Channel metadata enrichment now treats partial YouTube Data API responses as incomplete when public subscriber or video counts are missing.
- Public channel-page fallback runs when any required metadata field is missing, even if avatar and banner images were already returned.
- API and page metadata are merged field-by-field, preserving successful values while filling missing title, handle, subscriber count, video count, avatar, banner and latest-upload fields.
- Channel page parsing searches the initial-data tree for current subscriber/video text locations in addition to the legacy header metadata structure.
- Cached records missing subscriber or video counts are eligible for a refresh rather than being treated as complete for a full day.
- No YouTube cookies or credentials are used for public metadata lookup. Existing download watcher settings and subscription records are unchanged.

## Host build dependency correction retained

- The host project links `EtwNetworkTraffic.cs` and `HardwareSensors.cs` alongside `MonitorCore.cs`.
- The host project declares TraceEvent 3.1.21 and LibreHardwareMonitorLib 0.9.4 dependencies required by those linked source files.
