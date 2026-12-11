# Turbo mega mod

All project changes belong inside this mod directory. Do not modify original mods, game files, user settings, or saves as part of routine development.

Remote repository: https://github.com/Ivashkinss/Turbo-mega-mod-rimworld.git
Current user decision (18.11.2026): commit locally after accepted revisions. Standing permission: Claude pushes main to origin automatically after each major update — a stage or feature accepted by a real in-game run, or a significant rules/architecture change — without asking again. Small doc or queue edits ride along with the next major push. Executors (Gemini, Codex) do not push unless their TASK.md says so. Before pushing, check that the branch is not behind origin (no force push) and that no logs, saves, TestRuns/ or Tools/Build/ files are included. Last push: 21.11.2026, main at ff632a8 (version 0.16: Vehicle Framework, first vehicle, save hygiene); release branch v0.16.

Do not commit logs, saves, user configuration, credentials, or temporary game-test data. Preserve existing work in the remote repository. Run checks relevant to changed behavior before committing.

Versioning (user decision 19.11.2026): the build published on 19.11 is 0.10. Every push of a major update to GitHub raises the version by one hundredth: 0.11, 0.12 and so on. On each such push, bump `<modVersion>` in About/About.xml, the two `v0.xx` mentions in README.md (badge and the "Ранняя версия" note) and the description's first line. Commit, push main, then run `./Tools/publish_release_branch.ps1 -Version 0.xx -Push`. That rebuilds the player-only `release` branch, which the README download button serves as a zip, and tags `v0.xx`. The repository is public: README.md is the player-facing page, so keep internal process notes out of it (they belong in Documentation/DEVELOPMENT-NOTES.md and Delegation/).

The display name is Turbo mega mod. Preserve the technical packageId colonyproject.integrated to keep the existing enabled-mod configuration valid.

The user authorizes removing original mod folders after their components have been fully integrated and checked. Keep external dependencies and originals that are not yet integrated. Preserve a local ignored backup and the relative order of all remaining active mods when removing the retired originals from the active list. Do not treat this authorization as permission to remove unrelated mods.

## Multi-agent work (since 18.11.2026, updated 03.12.2026)

Three agents work on this project. Since 03.12.2026 (user decision) Antigravity in Orchestrator mode is the technical lead and sole owner of `Delegation/QUEUE.json`: it plans stages, manages the queue, writes prompts for Gemini Neon, and implements and verifies features locally. Codex is the on-duty executor and independent high-risk reviewer (`assignee: codex`, `Delegation/CODEX-WORKER.md`) for dangerous zones (pawns/WorldPawns, Scribe/saves, Harmony, outpost logistics, ransom). Gemini Neon (browser Canvas) generates art, XML packages, and content from `Delegation/Hydrogen/NN-*-PROMPT.md`. A high-risk change is accepted with both Codex review and a green in-game run. Read `Delegation/COORDINATION.md` before doing anything; it defines write permissions and hard rules.

`Delegation/QUEUE.json` is the sole task registry; only Antigravity (Orchestrator) edits it (since 03.12.2026). Each task has `assignee` (gemini|codex|claude) and `kind` (implement|run|accept). Executors write acknowledgements only to `Tools/Build/GeminiWorkerState/<id>.json` or `Tools/Build/CodexWorkerState/<id>.json` plus each task's permitted output. Worker instructions: `Delegation/GEMINI-WORKER.md`, `Delegation/CODEX-WORKER.md`.
