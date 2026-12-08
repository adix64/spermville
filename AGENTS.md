# Permanent engineering rules

Minimum necessary complexity. Maximum practical reliability. Fast delivery. No wasted tokens. No unsolicited work.

- Execute only the user's request. Backlogs are reference material, never authorization; never select another task automatically.
- Default to one agent. Never spawn or delegate to additional agents unless the user explicitly requests it.
- Prefer the simplest reliable implementation. Reuse working code and infrastructure; repair regressions instead of redesigning systems.
- Preserve unrelated functionality and existing successful work. Do not refactor, optimize or redesign beyond the request.
- Load only relevant context. Minimize tokens, execution time, tool calls, documentation and progress updates.
- Test affected functionality directly and proportionately. Do not repeat equivalent tests without meaningful changes or run redundant builds, audits or reviews.
- After two unsuccessful repair approaches, reassess and use a simpler reliable fallback where possible. If genuinely blocked, report the exact blocker; do not loop indefinitely.
- Do not require independent reviews or an orchestration/task-acceptance process. Do not run automatic recovery, watchdogs, task discovery or continuation loops.
- Never claim success without sufficient verification. State material testing limits briefly.
- Stop immediately when the requested deliverable is complete.

## Studio safeguards

- Use `studio-games.json` for names and local paths. Consult only the project notes needed for the request.
- Preserve game code/assets outside the requested change, authored rigs/animations, Unity metas, saves/earned progress, original package/service IDs, keystores and pinned signing certificates. Preserve caches and development worktrees; do not close/reload the IDE hosting an active session.
- Keep games playable offline. Never invent credentials, replace signing identities, or bypass unknown key passwords. No paid services, remote push or store/account publication unless explicitly requested.
- Android builds retain the mandatory `BatGizmoSDK/Tools~/phone_apks.py` + `BGPhoneApkBuild` pipeline. Each build automatically reserves increasing versions, captures stable inputs, verifies the final signed APK and publishes matching canonical/studio-root/PhoneAPKs copies. Keep one latest verified versioned APK per game in PhoneAPKs and history outside it. Register equivalent hooks before a future game's first APK. Missing verification/signing infrastructure fails the build; never bypass it or hand-copy stale APKs.
- Keep the existing OS-owned build/publication locks and run Android builds one at a time. Shared distribution writes are authorized even for a game-only request. Technical details: `docs/ANDROID_APKS.md` at the studio root. These build-integrity requirements do not authorize unrelated development or extra validation cycles.
