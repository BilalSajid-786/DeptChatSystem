# Release Plan: DeptChat 1.0.13 (build 17)

**RELEASED 2026-11-30 (about 20:39-20:50 UTC on 29 Nov).** R1-R8 done; owner checked a phone (forced update, features OK). Tag `v1.0.13-b17` = cf5d026. Live images: API 435f187ea5a6, web b2b496f7b74b. Backup `/root/backups/DeptChatDb_pre_1013_20261130.bak`; previous images `rollback-pre-1013` (API fc8170be8022, web b8eb155560b3) with `.tar.gz` copies; full rollback `deptchat-api:rollback-b18`.

API + mobile app (forced update) + web app, released together from `main`.
No secrets in this file. Passwords are typed by the owner on the day.
Same procedure as 1.0.12 (`RELEASE_PLAN_1.0.12.md`); only the differences and the steps are listed here.

## 1. What goes live

| Part | From | Live today |
|---|---|---|
| API | `main` (4aaaedd or later) → tag `v1.0.13-b17` | `main` e4adf3b = `v1.0.12-b15`, image fc8170be8022 |
| Mobile app | `main`, **1.0.13 build 17**, forced update | 1.0.12 build 15 |
| Web app (departmentchat.tech) | same `main` commit | e4adf3b, image b8eb155560b3 |

New for users (REGRESSION_CHECKLIST.md BF-42 to BF-46, Part 2 §30):
- **Information lines** (bullets) and an **announcement** (moving bar) on the departments screen; admins and managers manage them (app card "Information & Announcement", web menu → `/admin/info`); 📋 copies a line.
- **Departments sorted by latest message** (server + web).
- **Web**: 😊 "deposit done" sticker for admins and managers; copy works where the browser blocks the clipboard.

Server: 2 new tables (`CompanyInfoItems`, `CompanyAnnouncements`) created by the API on start; nothing changed or removed. **No new `.env` settings, no compose or Caddyfile change** (checked against e4adf3b).

## 2. Decisions needed before release day

1. **Release window** (quiet hour; ~20 s reconnect for the API swap).
2. **Who checks the phone** (one phone still on 1.0.12 for the forced update).
3. **Release notes** (shown on the "Update Required" screen), draft:
   - • Important information from support on the main screen (tap 📋 to copy)
   - • Announcements shown as a moving bar
   - • Departments with the newest messages now appear at the top
   - • Other fixes and improvements
4. Optional, separate from this release: switch the chat hub access checks to **enforce** (live log shows 0 "would deny" since 23 Nov; settings change only, §28).

## 3. Preparation (no live changes)

| # | Step | Who |
|---|---|---|
| P1 | Team sign-off on v44-test (copy icon on a real phone, department order, information/announcement, web sticker). | Team |
| P2 | Version commit on `main`: csproj 1.0.13 / 17; `appsettings` AppVersion latest/minimum 1.0.13 build 17, `ForceUpdate` true, approved notes. | Claude, owner approves notes |
| P3 | Customer release APK from that commit (no test flags; clear `resizetizer` first), record sha256, upload to `/root/release-1013/`. | Claude |
| P4 | Dry run on the test server: temporary `AppVersion__*` override → a build-15 test app shows "Update Required 1.0.12 → 1.0.13"; release APK installs over it. Remove the override. | Claude |
| P5 | **Rollback prepared**: branch `release/rollback-b18` from e4adf3b (live 1.0.12 code) with app build 18 and `AppVersion` 1.0.12 build 18 forced; rollback APK (build 18); rollback API image `deptchat-api:rollback-b18` with that APK inside, `.tar.gz` copy in `/root/backups`. | Claude |

### Preparation status (2026-11-30)

| Item | State |
|---|---|
| P1 sign-off | Owner tested BF-40..46 on the test server; v44 copy icon and sort also checked on the emulator. |
| P2 version + notes | Done: `3bc9ab5` on `main` (1.0.13 / 17, forced, notes approved by the owner). |
| P3 release APK | `F:\Projects\DeptChatSystem\DeptChat-v1.0.13-b17.apk`, sha256 `b1444b0b4a42c7f50945e9ec71a6b6de2320b1f976dee3e8570e911f42f1a286`; no test features; uploaded to `/root/release-1013/`. |
| P4 dry run | Done on the test server: build-15 app showed "Update Required 1.0.12 → 1.0.13"; release APK installed over it (versionCode 17); override removed. |
| P5 rollback | Branch `release/rollback-b18` 7b9e631 (= live e4adf3b + build 18, AppVersion 1.0.12 build 18 forced); rollback APK `DeptChat-v1.0.12-b18-ROLLBACK.apk` sha256 `d17bffd075eff9f7a34a7401742de1b513594acde1f7bd8057c04b6c0f9a6cf1` (also in `/root/release-1013/`); image `deptchat-api:rollback-b18` ad7e7cd407a3 (APK inside), copy `/root/backups/deptchat-api-rollback-b18-ad7e7cd407a3.tar.gz`, worktree `/opt/deptchat-rollback-b18`. |

## 4. Release day (each step only after the owner's OK)

| # | Step | Check |
|---|---|---|
| R1 | **DB backup**: owner runs the backup script (types the sa password) → `/root/backups/DeptChatDb_pre_1013_<date>.bak`. | "BACKUP OK", size ~83 MB+ |
| R2 | Tag current images `deptchat-api:rollback-pre-1013` (fc8170be8022) and `deptchat-web:rollback-pre-1013` (b8eb155560b3) + `.tar.gz` copies; copy `Caddyfile`, compose, `.env` to `/root/backups/*.pre-1013`. | images listed |
| R3 | **Code**: `cp Caddyfile /root/backups/Caddyfile.pre-1013`; `git checkout -- Caddyfile`; `git pull --ff-only origin main` (at the version commit); `cp /root/backups/Caddyfile.pre-1013 Caddyfile`; Caddyfile md5 host = container. | `git status`: only Caddyfile modified |
| R4 | **APK**: `cp /root/release-1013/DeptChat-v1.0.13-b17.apk DeptChat.WebApi/wwwroot/apk/DeptChat.apk` (+ versioned copy). | sha256 = P3 |
| R5 | **API**: `docker compose build api`, then `docker compose up -d --no-deps api` (~20 s). | log: new tables created, no errors |
| R6 | **API checks**: `/api/app/version` = 1.0.13/17 forced; `/swagger` 404; `GET /api/info` 401 without sign-in; APK download name `DeptChat-v1.0.13-b17.apk`. | all OK |
| R7 | **Web**: `/opt/deptchat-web`: `git fetch && git checkout --detach origin/main`; build + restart `deptchat-web`. | departmentchat.tech loads; sticker button for staff; `/admin/info` |
| R8 | **Phone**: phone on 1.0.12 → "Update Required" → installs 1.0.13 → stays signed in; departments sorted; staff add a test line/announcement → appears on another phone and the web; 📋 copies; delete the test line. | OK |

If any check fails: **roll back first** (section 6), investigate afterwards.

## 5. After the release

| When | Step |
|---|---|
| First hours | Watch API log and problem reports; check the moving bar on cheap phones (heat/battery feedback). |
| After sign-off | Tag `v1.0.13-b17` on the released commit; REGRESSION_CHECKLIST.md: BF-42..46 and §30 "live since …", build rule "next release build 19+ (18 = rollback)". |
| Open items (not in this release) | Duplicate message numbers on simultaneous sends; dead FCM tokens; network reports from offline phones; real API address instead of sslip.io; hub checks to enforce; S5 `manager` password; remove `JWT_PREVIOUS_SECRET` after 2026-12-22. |

## 6. Rollback (whole release)

- **API**: `docker tag deptchat-api:rollback-b18 deptchat-api:latest && cd /opt/deptchat && docker compose up -d --no-deps api` (forces phones onto the 1.0.12 app as build 18).
- **Web**: `docker tag deptchat-web:rollback-pre-1013 deptchat-web:latest` and restart `deptchat-web`.
- **Database**: nothing to undo; the new tables are ignored by 1.0.12. Restore the R1 backup only if data is damaged.
- Keep all rollback images and `.tar.gz` copies; never `docker image prune -a` / `docker system prune -a` on the VPS.
