# Wireinput: rules for Claude

Wireinput tests mice, keyboards and gamepads on Windows and Linux. C#, .NET 10, Avalonia. It was the Polling Rate Tester, and
its look is the owner's own: dark, with cyan and purple. [CONTRIBUTING.md](CONTRIBUTING.md) tells where things are.

## Before calling a change done

```bash
dotnet test tests/Wireinput.Tests
lab/run.sh             # after changes in Measuring or in Input
lab/windows/run.sh     # after changes in Input/Windows or in the project file
```

After changing a page, look at the pictures (CONTRIBUTING.md).

## Never

- Create virtual devices with uinput on the user's computer, or read their real ones. The lab does it in virtual machines.
- Say that real devices or a real Windows work before the user has tried them. "How far you can trust it" in the README
  changes only then.
- Add a text in one language only.
- Commit, push, tag or release unless the user asks. A `v*` tag starts the release workflow.
