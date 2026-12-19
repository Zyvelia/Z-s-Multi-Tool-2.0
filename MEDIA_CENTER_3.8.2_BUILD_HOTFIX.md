# Media Center 3.8.2 build hotfix

- Fixed the final compiler error in `Downloader/ChannelRulesView.cs`: the preview list projection now uses the valid LINQ lambda operator `=>` rather than assignment `=`.
- Bumped the Media Center project and manifest version from 3.8.1 to 3.8.2 so Publisher emits a new package version.
- System Center remains at 2.4.1; its build passed in the supplied Windows build log.

The supplied build log reported one nullable warning in `AudioProcessor.cs` (CS8601); it is not an error and was not changed as part of this syntax hotfix.
