# ai-key-checker

[![Download](https://img.shields.io/badge/Download-latest-2ea44f?style=for-the-badge)](https://github.com/jaredfreellm/ai-key-checker/releases/latest/download/ai-key-checker.zip)

[Direct link](https://github.com/jaredfreellm/ai-key-checker/releases/latest/download/ai-key-checker.zip)

Portable Windows tool. Checks whether AI provider API keys are still valid. No installer, no telemetry.

## Usage

1. Run `ai-key-checker.exe`
2. Pick the file or paste the key
3. Press `Check`

## Screenshot

![window](docs/window.png)

## Build

Requires nothing but Windows. `csc.exe` ships with .NET Framework 4.x.

build.bat

Output goes to `dist\`.

## Limitations

- Windows only.
- Needs an outbound connection to the provider API.
- Does not store anything.
