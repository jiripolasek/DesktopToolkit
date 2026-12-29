# JPSoftworks Desktop Toolkit documentation

This branch contains the Astro Starlight site. Each component guide combines package metadata
and the library's `src/README.md` with an optional quick start from this branch.
NuGet uses a separate `src/PACKAGE.md`.

Use Node 24 or later and PowerShell 7.4 or later. To preview a specific library branch, run
`$env:COMPONENTS_ROOT = (Get-Location).Path` in that library checkout first. This is required
for separate clones and for the API reference. Otherwise the generator looks for a worktree
on `main` and falls back to the primary worktree if it contains the library.

To create a docs worktree, run `git worktree add ../DesktopToolkit-docs docs` from the library.
Switch to the documentation worktree in the same shell and run the following commands.

```sh
npm ci
npm run dev
npm run build
```

The component sync also copies the Gallery and Charts color icons into `src/assets/gallery-icons/`.
Edit the SVGs in the library checkout. To add a screenshot, capture the current Gallery window with
the sample open, save the PNG in `src/assets/gallery/` using the icon's base name, and add its caption
and guide slug to `src/components/gallery.ts`. The home page and the matching guide share that entry.
Astro builds small WebP previews and the viewer loads the original PNG on demand.

The header uses the [NuGet mark from Simple Icons](https://github.com/simple-icons/simple-icons/blob/develop/icons/nuget.svg)
and the 20 px regular Apps, Person, Weather Sunny and Weather Moon icons from [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)
([MIT license](public/licenses/fluent-system-icons.txt)). These SVGs use `currentColor` to follow the site theme.

The theme button follows the system until the reader chooses light or dark. It keeps Starlight's
`starlight-theme` preference. The ripple uses the View Transition API and respects reduced motion.

The sync copies each component's English RESW catalog to `public/localization-templates/`.
Edit the catalog in the library checkout. Link new templates from `src/content/docs/localization.md`.

To preview the API reference, use Windows with the .NET SDK specified in the library checkout's `global.json`, the .NET 10
runtime, and Windows SDK 10.0.19041.0. With `COMPONENTS_ROOT` set as above, run these commands
in the docs worktree.

```powershell
npm run build:api
npm run dev
```

The API reference uses DefaultDocumentation to combine the compiled assemblies with their XML comments. It is generated
in one build per library using the first target framework listed in the project. The Pages workflow builds the reference
and the Starlight site on changes to either branch and publishes the static output to the `github-pages` environment.
