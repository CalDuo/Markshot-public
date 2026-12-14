# Contributing to Markshot

Start with the [Windows build](README.md#building-from-source). Run `.\scripts\build.cmd` from the repository root. The dependency-free check runner opens a synthetic editor briefly. Its output goes under `artifacts\checks\`.

For a fast loop after building, run the editor on the sample without starting the tray app.

```powershell
if (Test-Path .\.tools\dotnet\dotnet.exe) {
    $env:DOTNET_ROOT_X64 = (Resolve-Path .\.tools\dotnet).Path
}
.\src\Markshot\bin\Release\net10.0-windows\Markshot.exe demo
```

## Making a change

- Describe the user-visible problem and keep the patch focused. Add a regression check for changes to geometry, decisions, exports, shortcuts or the clipboard.
- Keep the app local. Test with synthetic content such as `examples/dashboard.png`. Do not commit personal screenshots, exported reviews, credentials or settings.
- Run the checks and describe what you tried on Windows. For capture or display changes, include the Windows version, scale and monitor count. For visual changes, attach a synthetic before-and-after example.
- Update the [README](README.md) for visible behavior and the [review guide](docs/REVIEWS.md) when touching JSON or commands.

The [implementation notes](SPEC.md) explain where capture, state and rendering live. The [acceptance plan](tests/ACCEPTANCE-PLAN.md) covers interactive checks the automated runner cannot prove.

Use [Issues](https://github.com/CalDuo/Markshot-public/issues) for ordinary bugs. Follow [SECURITY.md](SECURITY.md) for sensitive reports.
