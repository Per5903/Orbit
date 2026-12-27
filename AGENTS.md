# Working on Orbit

Treat this repository, every release and every screenshot as public. Design for a fresh Windows installation, any Windows user name and empty application data. The interface is currently in Russian. Keep setup and download instructions accessible in English as well.

- Avoid host paths, machine-specific tuning, real Roblox names, session data and personal logs in commits. Use fictional fixtures. Keep existing preferences when changing first-run defaults.
- Never inspect, launch, focus, resize or tune a contributor's live Roblox clients during a build or test. Use isolated fixtures and an explicitly authorized test session for any separate manual verification.
- Keep sign-in inside Roblox. Do not collect credentials, disable challenges, install an executor, automate gameplay or start multiple clients.
- Keep desktop adjustments opt-in and reversible. State the difference between resident memory and committed memory. Report measurements separately for Orbit and Player.
- Build with `powershell.exe -NoProfile -File .\build.ps1 -Test`. Run `-FullTest` before a release, review the clean tree and verify SHA-256 hashes of the published files. Publish only reviewed source and the release allowlist.
- Update version metadata, bilingual documentation and release notes together. Never include a test catalog, WebView2 data folder, token or personal report in a release.
