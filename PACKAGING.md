LeXtudio.UI.Text.Core — Packaging and Signing
---------------------------------------------

This repository ships the `LeXtudio.UI.Text.Core` library. A release is built once,
by GitHub Actions, and signed on Windows.

Releasing
---------

1. Push a tag such as `v1.4.4`. `.github/workflows/publish-github-packages.yml` tests and packs that version, checks the
   symbols (`.github/check-symbols.ps1`), pushes the `.nupkg` to GitHub Packages and keeps the `.nupkg` and the `.snupkg` as
   the artifact `packages` for 90 days. GitHub Packages takes no symbol packages.
2. On Windows, with the code signing certificate in `Cert:\CurrentUser\My` and the GitHub CLI signed in:

   ```powershell
   ./dist.publish2nugetdotorg.ps1 -Version 1.4.4         # downloads and signs both files, pushes nothing
   ./dist.publish2nugetdotorg.ps1 -Version 1.4.4 -Push   # pushes both to nuget.org
   ```

A local signed build (Windows)
------------------------------

1. Requirements
  - .NET SDK (`dotnet`).
  - Windows with Windows SDK / Visual Studio installed (for `signtool.exe`).
  - A code-signing certificate available either as a PFX (`CERT_PFX_PATH` + `CERT_PFX_PASSWORD`) or
    installed in `Cert:\CurrentUser\My` (script can auto-discover if not provided).

2. Quick command (Windows)

  ```powershell
  cd external\coretext
  .\dist.all.bat Release
  ```

3. What `dist.all.bat` / `sign-and-pack.ps1` do
  - `dotnet build` the project outputs.
  - Use `signtool.exe` to sign compiled `.dll` and `.exe` outputs.
  - `dotnet pack --no-build` to create `.nupkg` files from the already-signed outputs.
  - Use `nuget.exe sign` to sign the `.nupkg` files and `nuget.exe verify` to verify signatures.

4. Environment variables supported
  - `CERT_PFX_PATH` and `CERT_PFX_PASSWORD` — prefer a PFX in CI.
  - `CERT_SUBJECT_NAME` — use a certificate present in `Cert:\CurrentUser\My` by subject name.

5. Notes
  - The script will download `nuget.exe` into `tools\` if not already present.
  - `signtool.exe` must be available (either in PATH or installed with the Windows SDK).
  - These packages are for trying things out: do not push them to nuget.org.
