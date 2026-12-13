# FamilyNest

A self-hosted family location sharing app. Family members see each other on a
map in real time, get alerts when someone arrives at or leaves a place (home,
school, work), and see low-battery and SOS alerts. Your server, your data: no
third-party location service and no paid SDKs.

<p align="center">
  <img src="mobile/ios/FamilyNest/Images.xcassets/AppIcon.appiconset/icon-60@3x.png" width="96" alt="FamilyNest icon">
</p>

## Features

- **Live family map**: everyone's latest location, battery level and last
  update time; markers move in real time (SignalR).
- **Background location sharing**: uploads when the phone moved more than 50 m
  or 5 minutes passed, also with the app closed and after a reboot. To save
  battery, Android uses GPS only while the phone moves (Wi-Fi/cell location
  when it stays put), delivers fixes in batches (the map can lag a few
  minutes), and below 20% battery skips GPS and sends a "still here" update
  every 15 minutes.
- **Places and alerts**: circular places (geofences) with arrival and departure
  alerts, checked on the server with PostGIS.
- **Member details**: a member's track and timeline for the last 24 hours.
- **Pause sharing**: a member can stop sharing at any time; the family sees that
  sharing is paused.
- **Invitations**: invite family members with a code valid for 72 hours.
- **Push notifications** (optional): place alerts, low battery and SOS through
  FCM (Android) and APNs (iOS).
- **Passwords**: change yours in Settings; if a member forgot theirs, another
  family member creates a one-time code for them in the app (no email needed).
- **English and Russian UI**, chosen in Settings.
- **Free maps**: MapLibre with OpenStreetMap data from OpenFreeMap, no API key.

## Architecture

```mermaid
flowchart LR
    App["Mobile app<br/>React Native"] -- "HTTPS + WebSocket" --> CF["Cloudflare Tunnel<br/>(optional)"]
    CF --> Nginx
    App -. "LAN / dev" .-> Nginx
    Nginx --> API["ASP.NET Core API<br/>REST + SignalR"]
    API --> PG[("PostgreSQL<br/>+ PostGIS")]
    API -. "optional" .-> Push["FCM / APNs"]
```

| Part                | Technology                                                                                        |
| ------------------- | ------------------------------------------------------------------------------------------------- |
| API                 | ASP.NET Core 9, EF Core, SignalR, JWT with refresh tokens                                         |
| Database            | PostgreSQL 16 with PostGIS (geofence checks)                                                      |
| Mobile              | React Native 0.88 (TypeScript, new architecture), React Query, zustand, MapLibre                  |
| Background location | Own native module: Android foreground service with the fused location provider; iOS Core Location |
| Hosting             | Docker Compose: API, migrations, PostgreSQL, Nginx, Redis, Seq, optional Cloudflare Tunnel        |

## What data is stored

Everything is stored only in your own PostgreSQL database (Docker volume
`familynest_postgres-data`). Nothing is sent to third parties, except push
notification texts to FCM/APNs when push is enabled. The phones load map
tiles from OpenFreeMap, which therefore sees which map areas are viewed (often
around the family), but never receives coordinates or member data.

### Location data

| Table                                 | What                                                                                                                                    | When it is written                                                                                                                                |
| ------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| `LocationSnapshots`                   | One row per upload: user, **latitude/longitude** (PostGIS point), accuracy in meters, **battery level** (%), time the phone recorded it | When a phone moved more than 50 m or 5 minutes passed, while sharing is on. About 12 rows per hour per member while stationary (4 on low battery), more while moving |
| `GeofenceEvents`                      | User, place, arrived or left, time                                                                                                      | When the server sees a member enter or leave a place (checked every 30 seconds)                                                                   |
| `Places`                              | Family, name, center point, radius                                                                                                      | When a member creates or edits a place                                                                                                            |
| `UserBatteryAlertStates`              | Whether a member's battery is currently low                                                                                             | With each upload, to send one low-battery alert, not many                                                                                         |
| `AspNetUsers.LocationSharingPausedAt` | When the user paused sharing (empty while sharing)                                                                                      | When sharing is paused or resumed                                                                                                                 |

While sharing is paused the server stores no locations (uploads are rejected)
and hides the member's latest location, but **earlier history stays**.

**Who can see it:** only members of the same family. The app shows the last
24 hours; the API serves any past day in 24-hour windows, so family members
can read the full history.

**How long:** **30 days**. Once a day (and a minute after the API starts) the
server deletes location history and place events older than that. It keeps
each member's last known location, so a member who stopped sharing still
shows when they were last seen, and their latest event per place, so a long
stay at a place does not trigger a false "arrived" alert. Change the number
of days with `LOCATION_HISTORY_DAYS` in `.env`. History grows by about 300
rows (tens of kilobytes) per member per day, more while moving.

### Other data

- **Accounts** (`AspNetUsers`): email, password hash (ASP.NET Core Identity,
  never the password itself), lockout state.
- **Sessions** (`RefreshTokens`): a hash of each refresh token with its expiry
  (365 days; the app renews it while in use, so you stay signed in unless the
  app is unused for a year). Expired and replaced ones are deleted a week later. If a phone
  misses the reply to a refresh (a lost mobile connection), the replaced token
  still works for 24 hours as long as its replacement was never used, so the
  app does not sign out.
- **Password reset codes** (`AspNetUserTokens`): a hash of the latest code a
  family member created, when, and the number of wrong guesses. A code works
  for 1 hour and allows 5 guesses; at most 5 codes per member a day. Setting a
  new password (with a code or in Settings) signs out the member's other
  devices.
- **Families**: name, members and join dates; invitation codes with their
  expiry (72 hours). Expired codes are deleted a week later.
- **Push devices** (`NotificationDevices`): each phone's FCM/APNs token in
  plain text (needed to send), and queued notifications (title, text, member
  and place ids) until delivered.
- **Logs**: the API does not log coordinates. Nginx logs request paths without
  query strings.

The phone itself keeps only the session (in the Android Keystore / iOS
Keychain), settings and whether tracking is on; no location history.

### Deleting data

There is no "delete account" or "leave family" function yet. Delete with SQL:

```bash
docker compose exec postgres psql -U familynest -d familynest
```

```sql
-- Remove a user and everything about them (locations, events, devices,
-- sessions, family memberships).
DELETE FROM "AspNetUsers" WHERE "Email" = 'someone@example.com';
```

## Repository layout

```
backend/            ASP.NET Core solution (Api, Application, Domain, Infrastructure, Tests)
mobile/             React Native app (Android and iOS)
  modules/          react-native-familynest-location: background tracking native module
infra/docker/       API Dockerfile and backend/API documentation
infra/nginx/        Nginx reverse proxy configuration
scripts/            Sample data seeding and app icon generator
compose.yaml        The whole server stack
```

More detail: [API and Docker notes](infra/docker/README.md) ·
[mobile app notes](mobile/README.md).

## Deploy the server

The server runs on any Linux machine with Docker Engine, for example a home
server or mini PC. It needs about 1 GB of RAM.

### 1. Install Docker

Install [Docker Engine with the Compose plugin](https://docs.docker.com/engine/install/)
and let your user run it:

```bash
sudo usermod -aG docker $USER   # then log out and in again
```

### 2. Get the code and configure it

```bash
git clone https://github.com/MichaelYakhnin/FamilyNest.git
cd FamilyNest
cp .env.example .env
chmod 600 .env
```

Edit `.env` and set at least:

| Variable                 | Value                                                                                                   |
| ------------------------ | ------------------------------------------------------------------------------------------------------- |
| `POSTGRES_PASSWORD`      | A strong password without semicolons, quotes or newlines, e.g. `openssl rand -hex 24`                   |
| `JWT_SIGNING_KEY`        | A random secret of at least 32 bytes, e.g. `openssl rand -base64 48`                                    |
| `ASPNETCORE_ENVIRONMENT` | `Production` (default). `Development` adds the API reference at `/scalar/v1`: only on a private machine |

Never commit `.env`; it is listed in `.gitignore`.

### 3. Start the stack

```bash
docker compose up -d --build
docker compose ps
```

The `migrate` service creates or updates the database schema and exits; the
API starts after it. The API is then available on the server at
`http://localhost:3000`. All ports are bound to `127.0.0.1`, so nothing is
reachable from other machines yet.

Check it:

```bash
curl -i -X POST http://localhost:3000/api/v1/auth/login \
  -H "Content-Type: application/json" -d '{"email":"x@example.com","password":"x"}'
# HTTP/1.1 401 Unauthorized means the API is running
```

All services restart automatically after a reboot (`restart: unless-stopped`).

### 4. Make it reachable from phones

Phones need an HTTPS address. The simplest way, without opening router ports
or managing certificates, is a **Cloudflare Tunnel** (free; needs a domain on
Cloudflare):

1. In the Cloudflare dashboard open **Zero Trust → Networks → Tunnels** and
   create a tunnel of type **Cloudflared**. Copy its token.
2. Add a **public hostname**, e.g. `familynest.example.com`, with service
   `http://localhost:3000`.
3. In `.env` on the server set:

   ```bash
   COMPOSE_PROFILES=tunnel
   CLOUDFLARE_TUNNEL_TOKEN=<the token>
   ```

4. Start the tunnel: `docker compose up -d`. Its log should show
   `Registered tunnel connection`: `docker logs cloudflared-map`.

Enable the `tunnel` profile on **one machine only**. If a development machine
runs the same tunnel, Cloudflare splits requests between two separate
databases.

Alternatives: any reverse proxy with TLS in front of port 3000 (Caddy, Traefik,
Nginx with Let's Encrypt), or a VPN such as Tailscale.

### Security checklist

The API is on the internet once the tunnel runs:

- Keep `ASPNETCORE_ENVIRONMENT=Production`.
- Never run `scripts/seed-sample-data.mjs` against it: the sample accounts
  share a published password. The script refuses non-local URLs, but with the
  tunnel running `localhost:3000` is public too.
- Anyone can register an account, but only members can see a family, and
  joining needs an invitation code.
- Seq (`localhost:5341`) has no authentication; keep it on loopback.

### Update

```bash
cd FamilyNest
git pull
docker compose up -d --build
```

Migrations run automatically on every start.

### Back up and restore

```bash
# Backup
docker compose exec -T postgres pg_dump -U familynest -Fc familynest > familynest-$(date +%F).dump

# Restore into an empty database
docker compose exec -T postgres pg_restore -U familynest -d familynest --clean --if-exists < familynest-2026-12-05.dump
```

### Optional: push notifications

Set `NOTIFICATIONS_ENABLED=true` and the FCM and/or APNs values in `.env`, then
`docker compose up -d`. See [push notifications](infra/docker/README.md#push-notifications).
The Android app also needs your Firebase `google-services.json` in
`mobile/android/app/` (never commit it).

## Build and install the Android app

Requirements: Node.js 22.11+, JDK 17 or 21, Android SDK (command-line tools are
enough) with `ANDROID_HOME` set.

```bash
cd mobile
npm install
cd android
./gradlew assembleRelease -PreactNativeArchitectures=arm64-v8a
# APK: mobile/android/app/build/outputs/apk/release/app-release.apk
```

Install it on a phone with `adb install app-release.apk`, or copy the file to
the phone and open it (allow installing from unknown sources). On the sign-in
screen tap **Change** next to the server and enter your address, e.g.
`https://familynest.example.com`. Then create an account, create your family
and invite the others from **Settings → Invite a family member**.

For location sharing to work with the app closed, allow location access **all
the time** when asked. On Samsung and other phones with aggressive battery
saving, also set FamilyNest's battery usage to **Unrestricted**.

The release build is currently signed with the debug key, which is fine for
installing it yourself. For Google Play,
[create your own upload key](https://reactnative.dev/docs/signed-apk-android)
and configure `signingConfigs.release` in `mobile/android/app/build.gradle`.

The iOS app is included but has not been built and tested yet (it needs a Mac
with Xcode: `cd mobile/ios && pod install`, then build in Xcode).

## Development

Run the server stack locally (without the tunnel profile) and the app against
it:

```bash
docker compose up -d --build                       # API on http://localhost:3000
node scripts/seed-sample-data.mjs                  # sample family (local only)
node scripts/seed-sample-data.mjs --live           # keeps moving one member

cd mobile
npm start                                          # Metro
npm run android                                    # emulator: server http://10.0.2.2:3000
```

With a phone on USB, forward the ports so the debug build reaches Metro and the
API: `adb reverse tcp:8081 tcp:8081 && adb reverse tcp:3000 tcp:3000`, then use
server `http://localhost:3000`.

Sample accounts: `parent@example.com`, `anna@example.com`, `dan@example.com`,
`maya@example.com`, password `FamilyNest!2026`.

Set `ASPNETCORE_ENVIRONMENT=Development` in `.env` for the interactive API
reference at `http://localhost:3000/scalar/v1`.

### Tests

```bash
# Backend (PostgreSQL integration tests run when FAMILYNEST_TEST_POSTGRES is set)
cd backend && dotnet test

# Mobile
cd mobile && npm test && npx tsc --noEmit && npm run lint
```

### App icon

The icon is generated from one design for Android and iOS:
`python3 scripts/generate-app-icon.py` (needs Pillow).
