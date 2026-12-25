# Contributing to DropFetch

Thank you for contributing to DropFetch. Keep pull requests focused, clean, and verified against both build targets.

## Language & Dependency Rules

DropFetch must compile cleanly with **both** the built-in Windows .NET Framework 4.x compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, C# 5.0, `/warn:4`) and `.NET 8.0-windows` (`DropFetch.csproj`).

Follow strict **C# 5.0** syntax in all `.cs` files:

- No string interpolation (`$"..."`) — use `string.Format(...)`.
- No null-conditional operators (`?.`, `?[]`) — use explicit `null` checks.
- No `nameof(...)` — use string literals.
- No expression-bodied members (`=>`) — use block bodies (`{ return ...; }`).
- No auto-property initializers — initialize properties in constructors.
- No `out var`, pattern matching (`is Type x`), tuples, or `using static`.
- **Zero NuGet packages:** rely only on standard .NET BCL and WinForms assemblies.

## UI Guidelines

- Use colors and fonts from `DropFetch.UI.Theme` rather than hardcoding palette values.
- Use `DarkCardPanel`, `AccentButton`, `ModernProgressBar`, `ToggleSwitch`, `PillBadge`, and `ControlStyler` from `DropFetch.UI.CustomControls`.
- Keep all process invocations (`yt-dlp`, `ffmpeg`, `ffprobe`) off the UI thread and marshal UI updates safely with disposal checks.

## Verification Checklist

Run all three checks before opening a pull request:

```powershell
.\build.ps1
.\test.ps1
dotnet build DropFetch.csproj -c Release
```

Add or update unit tests in `tests/DropFetchTests.cs` whenever modifying core parsing, argument generation, persistence, or UI shell behavior.
