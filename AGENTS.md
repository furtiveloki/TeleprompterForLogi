# AGENTS.md

Instructions for AI coding assistants working in this repository (Claude Code, Copilot, Cursor, Codex and others). People: see `README.md` and `CONTRIBUTING.md`.

## What this project is

Logi Actions SDK plugin (C#, net10.0) that controls the Teleprompter source from [obs-scroll-control](https://github.com/furtiveloki/obs-scroll-control) from an MX Creative Console or Loupedeck, over OBS's websocket server. Windows and macOS. It is separate from StreamAssistantForLogi and shares nothing with it. What to build: `docs/plan.md`. Release history: `CHANGELOG.md`.

## Commands

Run from the repo root.

| Task | Command | Side effects |
| --- | --- | --- |
| Build | `dotnet build -c Debug` | Copies `src/package/` into `bin/Debug/`, writes `%LocalAppData%\Logi\LogiPluginService\Plugins\TeleprompterForLogiPlugin.link` and reloads the plugin in Logi Plugin Service |
| Safe build (compile only) | `dotnet msbuild src/TeleprompterForLogiPlugin.csproj -restore -t:Compile -p:Configuration=Debug -p:SolutionDir=<repo root>/` | None |
| Test | `dotnet test --project tests/TeleprompterForLogiPlugin.Tests` | None. Bare `dotnet test` at the root builds the plugin project and so has the build's side effects |
| Lint and analysis | Part of the build; Markdown: `rumdl check .` | As for the build; `rumdl` has none |
| Dependency audit | `dotnet list src/TeleprompterForLogiPlugin.csproj package --vulnerable --include-transitive`, and the same for `tests/TeleprompterForLogiPlugin.Tests` | None |
| Secret scan | `gitleaks git --redact` | None |
| Hooks (once per clone) | `git config core.hooksPath .githooks` | None |
| Allow development builds (once per computer) | `logiplugintool devmode set true` | Turns off the signature check for all plugins; some may need a Logi Plugin Service restart to reload |
| Package | `dotnet tool restore`, then `dotnet logiplugintool pack ./bin/Release ./TeleprompterForLogi.lplug4` | None outside the repo |
| Install | `dotnet logiplugintool install ./TeleprompterForLogi.lplug4` | Installs the package into Logi Plugin Service |
| Redraw the plugin icon | `pwsh tools/make-icon.ps1` (Windows) | Overwrites `src/package/metadata/Icon256x256.png` |

Details:

- Always build from the root solution or pass `SolutionDir`. Building `src/TeleprompterForLogiPlugin.csproj` on its own puts intermediates in `src/obj/`, whose generated `.cs` files then break later builds with duplicate-attribute errors (fix: delete `src/obj/`).
- Lint: analyzers (`latest-recommended`) and `.editorconfig` style rules are enforced with warnings as errors, in both the plugin and test projects. Markdown config: `.markdownlint.json`.
- Test: xUnit v3 on Microsoft.Testing.Platform, set in `global.json`.
- Tests compile plugin sources as linked files (see `tests/TeleprompterForLogiPlugin.Tests/TeleprompterForLogiPlugin.Tests.csproj`), not via ProjectReference; add a folder there when its classes need tests.
- Dependency audit: the plugin has no NuGet packages, so DLLs bundled with `PluginApi.dll` are not covered. CI runs the test-project audit in `build.yml` and fails on any advisory.
- Secret scan: the pre-commit hook scans staged changes.
- Hooks: gitleaks pre-commit, Conventional Commits commit-msg.
- LogiPluginTool is pinned in `dotnet-tools.json`, the same version as CI.
- Release: push a `vX.Y.Z` tag. `.github/workflows/release.yml` gates on `build-and-test` and the CodeQL `Analyze` checks passing for the tagged commit, checks the csproj and manifest versions, `CHANGELOG.md` and `RELEASE_NOTES_vX.Y.Z.md`, then packs, verifies and publishes the GitHub release. Steps: `docs/release-process.md`.
- Manifest check: after any change to `LoupedeckPackage.yaml`, pack and run `logiplugintool verify <package>.lplug4` (it rejects unknown `supportedDevices` names); `logiplugintool metadata <package>.lplug4` shows what was parsed.
- Plugin log: `%LocalAppData%\Logi\LogiPluginService\Logs\plugin_logs\TeleprompterForLogi.log`.
- Debug: attach to `LogiPluginService.exe` (`.vscode/launch.json`).

## Must follow

<!-- Shared by every project that uses this template. Keep this block as it is; add project rules in the next section. -->

- **Commits:** Conventional Commits (`type(scope): description`; types feat, fix, refactor, test, docs, chore, build, ci; `!` for breaking changes), explaining why, not just what. One logical change per commit, with the build and tests green. The `commit-msg` hook checks the format.
- **Where work goes:** people, and AI sessions a person is watching, commit to `main` (unless "Branch strategy" below says otherwise). Autonomous agents with no one reviewing each step work on a short-lived `agent/<topic>` branch (in its own worktree when local), open a PR and stop. They never merge their own PR or push to `main`.
- **Tests first** for new logic and bug fixes: a failing test, then the code. Never delete or weaken a test to make it pass. Keep logic out of I/O, UI and framework code so it can be tested.
- **Zero warnings:** the build, analysers and lint run with warnings as errors.
- **Secrets:** never commit secrets, tokens, keys or personal data. The `pre-commit` hook runs gitleaks.
- **External input and APIs:** treat all external input as untrusted. Don't write an external API call or data model from memory: check it against the docs, a vendored spec or a real response.
- **Markdown** must pass `rumdl check .`: blank lines around headings, lists and code blocks; no bare URLs; generics such as `List<T>` in backticks; ordered lists that increment.
- **GitHub Actions:** pin every action to a commit SHA; a top-level `permissions: contents: read`; wider scopes only on the job that needs them.
- **Ask first** before breaking changes, new dependencies, schema or API changes, deleting code, authentication, cryptography, data storage, new network calls, or permission changes.
- **Docs:** when behaviour, architecture, dependencies or commands change, update the docs below in the same commit.

## Project rules

- `PluginApi.dll` isn't on NuGet and must never be committed or shipped (Logitech proprietary). The plugin's `PluginApi` reference is `Private=false`, and CI fails if the DLL appears in `bin/Release`.
- Connect only to OBS on this computer (`127.0.0.1`), because the plugin has the user's OBS password.
- Never save, log or display the OBS password, and never log a source's settings: they include the path of the user's script.
- No NuGet packages in the plugin: use .NET's own websocket client and SHA-256.
- Action class names and namespaces are saved in users' layouts. After `v1.0.0`, renaming one is a breaking change.
- `this.` on all member access, BCL type names (`String`, `Int32`, `Boolean`), `using` directives inside the namespace, Allman braces, `_camelCase` private fields (all from `.editorconfig`).
- One class per file; folders by role (`Actions/`, `Adjustments/`, `Obs/`, `Helpers/`) matching sub-namespaces of `Loupedeck.TeleprompterForLogiPlugin`.
- Infrastructure is `internal sealed`; SDK-facing action classes are `public`.
- Async: `ConfigureAwait(false)`, fire-and-forget as `_ = ...`, exception filters on specific types.
- `// VERIFY:` marks assumptions not yet confirmed against OBS or the SDK.
- Habits that keep CodeQL quiet, because the build's own analysers don't check them, in tests too:
  - `Path.Join`, not `Path.Combine`, which drops the earlier parts if a later one is an absolute path.
  - No `==` or `!=` on a `Double`. Use `Double.IsInteger`, a range, or compare whole records.
  - Put anything disposable in a `using` block, even when the test also calls `Dispose` itself.
  - Give a class its own `ToString` before turning it into text, and leave secrets out of it.
- Comments explain why, not what.

## Architecture

- `src/TeleprompterForLogiPlugin.cs`: plugin root. A universal plugin, so it works whichever application is in front. Owns the one `ObsClient`, and shows its status.
- `src/Obs/`: everything about OBS, with no SDK types except `PluginLog`.
  - `ObsClient`: keeps trying to connect, and holds the latest `ObsState`, a snapshot that is safe to read from any thread. `TrySend` queues a request without waiting.
  - `ObsSession`: one connection. One loop handles every message in turn, so replies and events can't overwrite each other out of order.
  - `ObsSocket`: the real websocket, behind `IObsSocket`. Tests use `FakeObs`.
  - `ObsServerSettings`: the port and password, from OBS's own settings file.
- `tests/TeleprompterForLogiPlugin.Tests/PackageTests.cs`: checks the manifest against the project, because mistakes there stop the plugin loading without an error.
- The buttons and dials aren't built yet: see `docs/plan.md`.

## OBS facts

- The protocol is documented in [obs-websocket's protocol.md](https://github.com/obsproject/obs-websocket/blob/master/docs/generated/protocol.md). Check requests and events there, not from memory.
- The source's kind is `furtiveloki_teleprompter`. The settings to use are `speed`, `paused`, `show_speed` and `scroll_by`.
- `scroll_by` is a running total of lines, and the text moves by the difference. It needs `teleprompter.lua` v3.1.0 or later.
- Jump Back and Return to Top are `TriggerHotkeyByName` with `teleprompter_back` and `teleprompter_top`.
- OBS sends `InputSettingsChanged` when a hotkey changes the speed or pauses (checked with OBS 33.0.3).
- Just after starting, OBS accepts connections but answers requests with code 207 (not ready). Try again shortly after (checked with OBS 33.0.3).
- OBS says requests made while the scene collection is changing can crash it, so nothing is sent between `CurrentSceneCollectionChanging` and `CurrentSceneCollectionChanged`.

## SDK notes

- Use the `logi-sdk` skill (from the `logi-actions-sdk` plugin); it searches a local copy of the SDK docs.
- `pluginFolderWin`/`pluginFolderMac` in `LoupedeckPackage.yaml` must match the build output folder (`bin/`), or the plugin won't load.
- `minimumLoupedeckVersion` must be 6.4 or later for a .NET 10 plugin (Logitech's Plugin Structure page).
- Development builds aren't signed, so Logi Plugin Service 6.5 loads them switched off (`enabled 'False'` in the plugin's log) unless developer mode is on. Turn it on with `logiplugintool devmode set true`, which turns off the signature check for every plugin. It needs LogiPluginTool 6.5 or later. `Plugin package verification failed` is still logged, and is harmless with developer mode on.
- Run `devmode` with the global tool (`dotnet tool update --global LogiPluginTool`). Through `dotnet logiplugintool` it got no response from the service, with the same version (checked with 6.5.0).
- `supportedDevices` names must exist in `Loupedeck.DeviceType` (MX Creative Console is `LoupedeckExtendedFamily`).

## Where to look

| When you are | Read |
| --- | --- |
| Writing or changing SDK code, the manifest or packaging | The `logi-sdk` skill, then "SDK notes" above |
| Adding or changing an OBS request or event | "OBS facts" above, then the protocol it links to |
| Deciding what to build, or how | `docs/plan.md` |
| Releasing | `docs/release-process.md` |
| Changing CI | `.github/workflows/`, `.github/actions/` and the `house-rules` skill |

## Docs that must change with the code

<!-- docs-sync and pr-checker read this table. -->

| Doc | Must change when |
| --- | --- |
| `README.md` | Features, actions, setup or commands users see change |
| `CHANGELOG.md` | Any user-visible change (under Unreleased) |
| `AGENTS.md` | Commands, rules or layout change |
| `docs/release-process.md` | Release steps or `release.yml` change |
| `docs/adr/` | A decision that is hard to reverse, or chosen over a real alternative, is made or changed (new ADR; never rewrite an accepted one) |

## CI

- `.github/workflows/build.yml` ("Build and test", windows-latest), check `build-and-test`: builds Release, runs the tests and the test-project dependency audit. This is the check that proves the tests passed.
  - `PluginApi.dll` isn't on NuGet, so CI silently installs Logi Options+ from Logitech's download and checks its Authenticode signature before building.
  - The Options+ install and the package-contents check are local composite actions in `.github/actions/`, shared with `release.yml`.
- `.github/workflows/codeql.yml`, checks `Analyze (csharp)` and `Analyze (actions)`: scans the C# source and the workflows on every push and PR to main and weekly, with `build-mode: none`, so it needs no `PluginApi.dll`.
  - The checks pass even when there are warnings or notes, so look for alerts after a push: `gh api "repos/furtiveloki/TeleprompterForLogi/code-scanning/alerts?state=open"`.
- `.github/workflows/markdown-lint.yml`, check `rumdl`.
- `.github/workflows/release.yml`: runs on `vX.Y.Z` tags only (see "Commands").
- Actions are pinned to commit SHAs. Dependabot (`.github/dependabot.yml`) raises:
  - one grouped PR a month to bump the actions;
  - a weekly grouped PR for the test project's NuGet packages;
  - a monthly one for LogiPluginTool.
