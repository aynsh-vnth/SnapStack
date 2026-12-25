# Contributing to SnapStack

A useful issue usually starts with a small reproduction. Use synthetic text and images, and say which result you expected. For a display problem, include Windows build, monitor arrangement, resolution, scale and the direction of the drag. Never attach a personal desktop capture.

## Local workflow

1. Use a Windows x64 machine with the .NET 10 SDK. Open `SnapStack.slnx` or work from a terminal.
2. Run `dotnet build SnapStack.slnx -c Release`.
3. Run `dotnet run --project tests/SnapStack.Tests -c Release --no-build`. A failure exits with a nonzero code.
4. Use [the opt-in checklist](docs/TESTING.md) if your change affects desktop capture, clipboard formats, hotkeys or the GUI. State what was actually tested.
5. Keep the diff focused and explain any new dependencies or memory costs. Include a deterministic regression case with a fix.

Keep image operations and geometry in `Core`. Use the existing native wrappers in `Windows` and the WPF controls in `UI`. Preserve the source pixel dimensions unless the user explicitly requests scaling or cropping. Dispose native and managed image resources when ownership ends.

## Review checklist

- No hidden startup changes, background screen reads, clipboard polling or telemetry.
- No screenshots, personal paths, build directories or diagnostics in a pull request.
- New controls have names, keyboard behaviour and light/dark contrast.
- Exported images contain only intended pixels. Inspect the actual saved file.
- Update the relevant help, limitations and tests.

By contributing, you agree to license your contribution under the [MIT licence](LICENSE) and follow the [code of conduct](CODE_OF_CONDUCT.md).
