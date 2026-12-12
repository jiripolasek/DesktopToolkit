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

## Repository skills

Use the skill that fits the request. If your tool does not discover skills,
read the linked instructions directly. Run `./eng/` commands from the repository
root. Check for more specific `AGENTS.md` instructions in the affected directory.

- [`toolkit-component`](.agents/skills/toolkit-component/SKILL.md) for designing, adding or changing components.
- [`toolkit-component-review`](.agents/skills/toolkit-component-review/SKILL.md) for reviews and compatibility decisions.
- [`toolkit-component-docs`](.agents/skills/toolkit-component-docs/SKILL.md) for Gallery samples, guides and screenshots.
