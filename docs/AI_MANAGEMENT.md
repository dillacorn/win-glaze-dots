# Optional AI Management

WGDot manages optional native Windows AI components. OpenCode v2 provides the conversational TUI. Neither profile installs AI software, downloads models, starts a server, signs in, or enables remote access by default.

Open **AI Management** in `wgdot`, or run `wgdot ai`. All native terminal selectors share numbered actions, Up/Down wrapping, PgUp/PgDn, Home/End, Enter, and Q/B/Esc to return. Group headings are display-only; pagination accounts for terminal size, and full selected labels and notices remain visible. Fixed action menus remember their last real action while the process runs; transient choices keep explicit defaults. Checklists use number + Enter to focus, Space to toggle, and a separate Enter to accept; existing bulk A/N and browser E controls remain available where applicable. AI is independent of the ordinary software catalog and stable dot updates.

## Evidence-first personality

WGDot uses the public MIT-licensed [LLM-personality README](https://github.com/dillacorn/LLM-personality/blob/main/README.md) as the same canonical source as Awtarchy. The exact instruction block is fetched over bounded HTTPS and validated against its advertised character count before being written to native OpenCode's global `AGENTS.md` (path resolved by the client). Normal `wgdot update` detects installed OpenCode and refreshes unchanged managed instructions after an approved apply. Managed OpenCode installs and updates also refresh them. Existing user-managed files and opt-outs are preserved; independent installations are only refreshed if the personality was explicitly enabled. No new connection or credentials are needed. If the upstream is offline or invalid, the last installed instructions remain; first-time offline installs skip the personality. Launching OpenCode does not fetch anything. Instructions supplement repository guidance and do not enforce tool permissions.

In AI Management > Preferences, toggle **Evidence-first personality** or choose **Update personality** to refresh without updating WGDot. Restart OpenCode or start a new session after updating.

```text
wgdot ai personality status
wgdot ai personality toggle
wgdot ai personality update
```

## Setup and commands

Use Guided setup for OpenCode only, local Ollama, remote Ollama, or native cloud-provider authentication. Each package operation, provider change, model download and service start is explicit. Local inference consumes memory and disk; remote/cloud providers may receive prompts and project data and may require accounts or incur charges. Obtain software and data approval on managed machines. WGDot does not collect credentials or bypass policy.

```text
wgdot ai
wgdot ai status
wgdot ai setup
wgdot ai install opencode
wgdot ai update opencode
wgdot ai uninstall opencode
wgdot ai install ollama
wgdot ai service status
wgdot ai service start
wgdot ai service stop
wgdot ai configure local
wgdot ai configure remote https://approved-server.example
wgdot ai recommend
wgdot ai models
wgdot ai models list
wgdot ai models browse ollama
wgdot ai models browse huggingface
wgdot ai models pull qwen3:4b
wgdot ai models pull-hf OWNER/REPO:QUANTIZATION
wgdot ai models show MODEL:TAG
wgdot ai models test MODEL:TAG
wgdot ai models select MODEL:TAG
wgdot ai models loaded
wgdot ai models unload MODEL:TAG
wgdot ai models remove MODEL:TAG
wgdot ai inference
wgdot ai preferences
wgdot ai mcp
wgdot ai plugin
wgdot ai remote
wgdot ai shortcut
wgdot ai launch --continue
wgdot ai launch --new
```

Replace example server and model names with exact approved values. Hugging Face uses Ollama's native `hf.co/OWNER/REPO:QUANTIZATION` references; review model architecture, license and capabilities. Model inventory comes from the selected server and is separate from browser libraries. Remote inference is sized on the server, not the client. Hardware recommendations use native Windows RAM and DXGI dedicated VRAM, reserve memory and estimate model/context overhead. They are estimates, not guarantees or performance measurements. Actual model capabilities and observed context/allocation are checked by the recommended setup's synthetic inference test.

## Installation and ownership

OpenCode's current official Windows distribution is a standalone CLI archive. WGDot checks official stable v2 release metadata, probes exact WinGet identity `Anomaly.OpenCode` and the same version/architecture, and uses a WinGet download only if it matches an official release SHA-256. Stale/missing/non-applicable package results may offer a separately confirmed official standalone download. Ambiguous WinGet errors, policy blocks, transport failures, or hash mismatches stop rather than silently bypassing the package manager. OpenCode x64 baseline is the standalone default; ARM64 is supported where an official archive is available. Ollama's verified x64 archive is standalone to avoid the tray installer's automatic startup. The matching optional ROCm archive is offered on detected AMD hardware. Vulkan/native auto backend remains upstream-owned. Other architectures and custom package methods require native upstream installation.

Managed binaries live under `%LOCALAPPDATA%\wgdot\ai`. File-inventory receipts guard updates and uninstall against changed or unrecognized files. Old versions and explicitly removed packages are retained as recovery copies; model/config/session data are separate. Independently installed clients and command wrappers are not adopted, overwritten or removed. WGDot can register an optional native PATH entry and removes only its recorded exact segment. Existing independently owned PATH entries are untouched. Newly installed OpenCode initializes the system theme only if no native config exists; existing custom theme settings are retained. Existing plain JSON provider and MCP configuration is edited only with confirmation, preservation of unrelated keys, local backup and concurrent-change checks. JSONC, duplicate keys, legacy configuration, authenticated/custom Ollama endpoints and other unsupported formats require native configuration.

## Sessions, service and launchers

Super+O in Normal and Work (global and noalt) toggles a dedicated centered floating Windows Terminal titled WGDot OpenCode. It minimizes/restores the exact Windows Terminal window rather than closing it. A cloaked window on another GlazeWM workspace is not forcibly uncloaked; switch to its workspace. When the client is absent the binding is inert. The managed Start menu shortcut focuses or opens that same window. Quitting the native TUI returns to AI Management in the same terminal. Direct `opencode` invocations and `wgdot ai launch` without `--return-menu` retain native behavior. Native OpenCode background server controls are in Preferences.

Ollama service control is a user-level, explicitly started native `ollama serve` process bound to 127.0.0.1:11434 with cloud disabled. No scheduled task or persistent WGDot worker. Stop terminates only the verified WGDot-started process and may interrupt inference. External listeners are not controlled. Context policy is applied only to the next WGDot-owned server start; existing/independent processes are not restarted automatically. Remote access uses native OpenCode pairing after confirmation. Server exposure remains an explicit approval decision. Local Ollama LAN/VPN server sharing is not configured by WGDot; use an independently managed approved server. Native authentication, MCP and plugin controls keep credentials in OpenCode. Installing a plugin or local MCP server runs trusted code under the user account and requires approval.

Official resources: [OpenCode installation](https://opencode.ai/docs), [CLI commands](https://opencode.ai/docs/cli/commands), [Ollama Windows](https://github.com/ollama/ollama/blob/main/docs/windows.mdx), [Ollama library](https://ollama.com/library), [Hugging Face GGUF](https://huggingface.co/models?library=gguf), [Windows Terminal](https://learn.microsoft.com/windows/terminal/).

## Private development validation

For unreleased private development, use an exact verified checkout of the private Forgejo branch on a disposable Windows user/VM, not a work PC without approval. The private checkout test script is a development-only PowerShell 5.1 validation entrypoint; the WGDot runtime has no PowerShell execution dependency. It compiles with the built-in .NET Framework compiler, runs repository regression tests and native isolated self-tests, and can optionally install the verified local runtime with a private-checkout refresh pin. It never fetches the branch from public GitHub. It does not change execution policy. If script execution is blocked, use an approved test machine rather than bypassing it.

1. Clone the private branch from the authorized Forgejo remote; verify the expected full commit and clean working tree.
2. Run `powershell.exe -NoProfile -File tests\test-ai-management.ps1 -ExpectedRevision FULL_SHA -ExpectedOrigin https://forgejo.example.net -ExpectedBranch BRANCH` for compilation/regression checks. Add `-TestInteractiveConsole` in a non-elevated interactive Windows desktop session to run the keyboard navigation/cancellation smoke test (not run by headless CI). Add `-InstallForReview` only on an approved disposable test account to replace the WGDot runtime with this candidate after tests pass. No AI software is installed by the test script.
3. Run `wgdot status` and verify the exact revision and pinned local checkout. Run `wgdot` then AI Management. Test numeric/arrow navigation, Q/B/Esc, cancellation, short terminal paging, and all original maintenance actions (do not apply stable updates during private testing).
4. Verify absent-client state; cancel setup and ensure no AI package, model, server or account is created. Install OpenCode explicitly, inspect actual version, verify system theme with a new config, and repeat with a custom config. Verify native command PATH registration if selected, Start menu entry, resume/new session and quit-to-menu. Close all native OpenCode clients and explicitly stop its background service before update/removal.
5. Install Ollama only if approved. Test absent/stopped/running labels, start/stop, loopback-only listener and cloud-disabled setting, and refusal to control an independent existing server. Check native GPU/RAM estimates, model library links, exact tag/GGUF download, inventory, inference, default selection, unload, deletion and error/cancel behavior. Verify model/context output and that no cloud model was selected automatically.
6. Test remote setup using an approved server. Verify canceled setup changes nothing, model list is server-specific, no local server is started, and client RAM is not used for remote recommendations. Test native provider sign-in, MCP/plugin add/toggle/remove and remote pairing only with approved disposable credentials and services. Disable remote access afterward and verify state.
7. On the disposable account, back up the live GlazeWM config and deploy each candidate profile in turn; reload using native GlazeWM. Test Super+O with no OpenCode, with an active conversation, from noalt, and across workspaces/displays. Verify a single centered floating terminal, minimize/restore, no process termination, native Start menu focus and return to AI Management after quit. Restore the original config after testing.
8. Verify update and uninstall preserve independent installs, custom JSON/JSONC/theme/credentials, sessions and models; deliberately modify a managed fixture and verify destructive maintenance refuses it. Review recovery copies and report their disk usage. Check blocked package acquisition and invalid digest paths using a test fixture/approved network; do not bypass workplace protection.

Private branch tests use the local pin; stable apply clears it. The non-elevated private Forgejo Windows runner validates the exact feature revision, runs native selector and launch/return-to-menu fixtures, and compiles the native console smoke-test harness. These fixtures do not install AI software or execute a real OpenCode session. Interactive console execution remains a separate opt-in desktop test. CI reports graphical hotkeys, interactive console behavior, live installation, inference, GPU/ROCm and policy checks separately as not run unless actually exercised. Maintainers may explicitly defer manual tests for a release; do not describe deferred tests as passed. No token manipulation or runner permission changes are used.
