# Making a release

For the maintainer. A release is a zip of the framework-dependent app (the files `dotnet publish` makes, nothing else) on a GitHub release. Visitors unzip it and run TrayAnywhere.exe (README "Install"). Why this way: docs/decisions.md, 2026-11-18; measurements: docs/research/release.md.

All commands run in PowerShell in the project folder.

1. Run the checks in CLAUDE.md "Build specifics" on the commit to release.
2. Raise `<Version>` in src/TrayAnywhere/TrayAnywhere.csproj (0.1.0, 0.2.0, ...). In CHANGELOG.md, put Unreleased's lines under a new heading `## X.Y.Z - YYYY-MM-DD` (for 0.1.0: fill in its date). Commit and push.
3. Build the zip in `release\` (gitignored). It is published there, not to `publish\`, which is locked while the everyday copy runs from it:

   ```powershell
   $version = dotnet msbuild src/TrayAnywhere -getProperty:Version
   Remove-Item -Recurse -Force release -ErrorAction SilentlyContinue
   dotnet publish src/TrayAnywhere -o release\tray-anywhere
   Compress-Archive -Path release\tray-anywhere\* -DestinationPath "release\tray-anywhere-$version.zip"
   ```

4. Check the zip: unzip it into a temp folder and start it there with the GUI test's options (its own lock, settings file and registry key, so it leaves the everyday copy's alone). "Runs" means it started and stayed up for 5 s; the script then closes it. It also lists the app's windows: its floating buttons have the class `WindowsForms10.Window...`, a message box `#32770`, which means it failed even if the script says "Runs" (a message box keeps the app running). Don't run the GUI test at the same time: they share a lock, so the check would only show "already running":

   ```powershell
   $check = "$env:TEMP\tray-anywhere-release-check"
   Remove-Item -Recurse -Force $check -ErrorAction SilentlyContinue
   Expand-Archive "release\tray-anywhere-$version.zip" $check
   $app = Start-Process "$check\TrayAnywhere.exe" -ArgumentList "--gui-test", "--settings", "$check\settings.json", "--registry-key", "Software\tray-anywhere-gui" -PassThru
   Start-Sleep 5
   Add-Type -AssemblyName UIAutomationClient
   $mine = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $app.Id)
   [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $mine) | ForEach-Object { "window: $($_.Current.ClassName)" }
   if ($app.HasExited) { "Failed: exit code $($app.ExitCode)" } else { "Runs"; Stop-Process -Id $app.Id }
   ```

5. Push the release commit (step 2) first. Upload the zip as a draft release (only the repo's owner sees a draft), its tag set to that commit with `--target` (the commit whose hash the exe carries), and open its page to download the zip and try it as a visitor would. The notes file (outside the repo) holds two lines, then the version's CHANGELOG section as it is (since 0.2.0; 0.1.0 had the first line only):

   - `Unzip into a folder you keep and run TrayAnywhere.exe. Needs the .NET 10 Desktop Runtime: see the README.`
   - `To update: Exit tray-anywhere, unzip over the old folder; your settings stay.` (plus anything users must do after updating)

   ```powershell
   gh release create "v$version" "release\tray-anywhere-$version.zip" --draft --target (git rev-parse HEAD) --title "tray-anywhere $version" --notes-file "$env:TEMP\tray-anywhere-$version-notes.md"
   gh release view "v$version" --web
   ```

6. Publish it: on its page, Edit, then Publish release (or `gh release edit "v$version" --draft=false`; used for 0.1.0). GitHub then makes the tag `v$version` on the `--target` commit (without `--target`, as for 0.1.0, on main's newest pushed commit at that moment).
