### Install the component on its own

If your app already has [Desktop Toolkit Controls](../controls/), continue to the example. Otherwise, install the published preview from your WinUI app's project directory.

```powershell wrap
dotnet add package {{packageId}} --prerelease
```

For changes that are only in the source checkout, [build the packages locally](../../getting-started/#build-packages-locally) and use `--version {{version}}` in place of `--prerelease`.
