# Repository conventions

Use basic ASCII in code, code comments, and XML documentation. Preserve existing diacritics in shared headers.
Match the file's existing line endings and keep comments brief.
Keep each component's package, tests, samples, and development app together in its component directory.

## Desktop Toolkit components

Use the [component checklist](eng/COMPONENT-CHECKLIST.md) and [standards](eng/COMPONENT-STANDARDS.md)
for the affected work. Follow Windows App SDK and WinUI API conventions and explain
intentional differences. Require Native AOT support, keep `UserControl` out of the
public API and match WinUI styling. Plan compatibility for existing consumers
before changing a shipped contract.

Repository skills cover [component development](.agents/skills/toolkit-component/SKILL.md),
[review and compatibility](.agents/skills/toolkit-component-review/SKILL.md) and
[samples and docs](.agents/skills/toolkit-component-docs/SKILL.md).
