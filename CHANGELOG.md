# Changelog

## 0.1.1

- Introduce a green, cyan and blue glass icon across the Windows app, tray, hover previews and installer. Use brighter arrows at 16, 20 and 24 pixels.
- Add nine icon sizes and check the embedded resources, including transparency, in the Windows test suite.
- Refresh the English and Simplified Chinese project pages. Add quick starts in eight more languages and direct links for both Windows packages.

## 0.1.0

First public Windows x64 release.

- Preview local conversations in a scrollable, non-activating bubble. Navigate by turn or jump back to the latest update.
- Read sidebar button labels through Windows UI Automation, including grouped pinned rows. Fall back to local OCR and glyph matching when a label is clipped.
- Match unnamed conversations by their short first-message label. Show the newest meaningful turn for identical names.
- Track current operations separately from the last three finished steps. Show a filename when the source identifies one.
- Hand off a native link or a Markdown draft with two drags. Reject a stale payload when the source changes.
- Switch between English and Simplified Chinese, follow the system theme and run a local compatibility check.

The release targets the packaged Windows Codex desktop client. The storage schema, visible controls and copy menu can vary between client builds. See [compatibility notes](docs/compatibility.md).
