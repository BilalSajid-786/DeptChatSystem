# Release Plan: DeptChat 1.0.14 (build 19), app only

**RELEASED 2026-11-30 (about 22:08-22:12 UTC on 29 Nov).** R1-R7 done; owner checked a phone (forced update, keyboard OK). Tag `v1.0.14-b19` = 259b713. Live API image 1aa432ddb8ed; previous API `rollback-pre-1014` (435f187ea5a6) with `.tar.gz`; full rollback `deptchat-api:rollback-b20`; DB backup `/root/backups/DeptChatDb_pre_1014_20261130.bak`. Web unchanged (b2b496f7b74b).

Mobile app change only (BF-47: text fields stay above the keyboard; no suggestions on password fields).
No API code, web or database change. The API is still rebuilt and restarted once, because the APK
customers download and the "Update Required" version are inside the API image (~20 s reconnect).
Same procedure as 1.0.13 (`RELEASE_PLAN_1.0.13.md`) without the web step. No secrets in this file.

| Part | From | Live today |
|---|---|---|
| App | `main` 07b6585, **1.0.14 build 19**, forced; notes approved: "Text fields stay visible above the keyboard on all phones" / "Small fixes and improvements" | 1.0.13 build 17 |
| API | same commit (code unchanged since `v1.0.13-b17`, only `AppVersion` + APK) | `v1.0.13-b17` cf5d026, image 435f187ea5a6 |
| Web | unchanged | b2b496f7b74b |

## Preparation (no live changes)

| # | Step |
|---|---|
| P1 | Owner tested v45-test on Infinix: fixed. |
| P2 | `feature/keyboard-fields` merged into `main` (3aa1073); version commit 07b6585. |
| P3 | Customer release APK (no test flags) → sha256, upload to `/root/release-1014/`. |
| P4 | Dry run on the test server: a build-17 app shows "Update Required 1.0.13 → 1.0.14"; release APK installs over it. |
| P5 | Rollback: branch `release/rollback-b20` 3521166 (= live `v1.0.13-b17` + build 20, `AppVersion` 1.0.13 build 20 forced); rollback APK; image `deptchat-api:rollback-b20` with that APK, `.tar.gz` copy in `/root/backups`; worktree `/opt/deptchat-rollback-b20`. |

### Preparation status (2026-11-30): all done

- P3: `DeptChat-v1.0.14-b19.apk` sha256 `1cf7a7da25d28796ab0b76570757a7c560e464df42dc8e650ff442df111cbc93` (keyboard fix inside, no test features), in `/root/release-1014/`.
- P4: dry run OK: build-17 app showed "Update Required 1.0.13 → 1.0.14"; release APK installed over it (versionCode 19); override removed.
- P5: rollback APK `DeptChat-v1.0.13-b20-ROLLBACK.apk` sha256 `fb9512f4bd0c17925372bdfe8fb43aedd434bf306b3e1aedac9a6e44ddeaad7b`; image `deptchat-api:rollback-b20` e70d01199996 (APK inside, 1.0.13 build 20 forced); copy `/root/backups/deptchat-api-rollback-b20-e70d01199996.tar.gz` (231 MB, gzip OK).

## Release day (each step only after the owner's OK, ~15-20 min)

| # | Step | Check |
|---|---|---|
| R1 | DB backup (owner types the sa password) → `/root/backups/DeptChatDb_pre_1014_<date>.bak` | BACKUP OK |
| R2 | `docker tag deptchat-api:latest deptchat-api:rollback-pre-1014` (+ `.tar.gz`); copy compose, Caddyfile, `.env` → `*.pre-1014` | image listed |
| R3 | `/opt/deptchat`: save Caddyfile, `git checkout -- Caddyfile`, `git pull --ff-only origin main`, copy Caddyfile back; md5 host = container | only Caddyfile modified |
| R4 | `cp /root/release-1014/DeptChat-v1.0.14-b19.apk DeptChat.WebApi/wwwroot/apk/DeptChat.apk` (+ versioned copy) | sha256 = P3 |
| R5 | `docker compose build api` then `docker compose up -d --no-deps api` | 0 errors in log |
| R6 | `/api/app/version` = 1.0.14/19 forced with the notes; download name `DeptChat-v1.0.14-b19.apk`; `/swagger` 404 | OK |
| R7 | Owner: phone on 1.0.13 → "Update Required" → installs 1.0.14 → stays signed in → sign-in keyboard OK (sign out/in once) | OK |

Web: nothing to do (no web change).

## Rollback

- API: `docker tag deptchat-api:rollback-b20 deptchat-api:latest && cd /opt/deptchat && docker compose up -d --no-deps api` (~20 s): forces phones onto the 1.0.13 app as build 20.
- Web, database: nothing.

## After the release

Tag `v1.0.14-b19`; REGRESSION_CHECKLIST.md: BF-47 live, build rule "next release build 21+ (20 = rollback)".
