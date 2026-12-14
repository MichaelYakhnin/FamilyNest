# Local Docker Compose

From the repository root, copy `.env.example` to `.env` and set these values:

- `POSTGRES_PASSWORD`: a strong password without semicolons, quotes, or newlines
  (it is embedded in an Npgsql connection string).
- `JWT_SIGNING_KEY`: a random secret of at least 32 UTF-8 bytes.
- `CLOUDFLARE_TUNNEL_TOKEN`: the token of the Cloudflare tunnel that publishes
  the API. The `cloudflared-map` service uses host networking, so point the
  tunnel's public hostname at `http://localhost:3000`. It starts only with
  `COMPOSE_PROFILES=tunnel` in `.env`; enable that on one machine only, or
  Cloudflare splits requests between machines with separate databases.

Do not commit `.env`. Start the stack with `docker compose up --build -d` and stop
it with `docker compose down`. The migration service waits for PostgreSQL and
applies EF Core migrations before the API starts. Named volumes retain data
after stopping the stack; changing the PostgreSQL password in `.env` does not
change the password in an existing database volume. Starting Seq accepts its
container license via `ACCEPT_EULA=Y`.

Push delivery is disabled by default. To enable it, set `NOTIFICATIONS_ENABLED`
to `true` and provide the FCM service-account values and APNs team, key, bundle,
and private-key values in `.env`. PEM private keys should use literal `\n`
sequences for line breaks. `APNS_USE_SANDBOX` defaults to `true`; set it to
`false` for production APNs. The low-battery threshold defaults to 10 percent.
Never commit provider keys or device tokens.

The PostgreSQL integration tests run when `FAMILYNEST_TEST_POSTGRES` is set to
the connection string of a migrated test database with PostGIS enabled. Without
it, those tests are skipped. Use a dedicated test database; tests roll back or
remove their test data when finished.

Local URLs:

- API through Nginx: `http://localhost:3000`, and publicly through the
  Cloudflare tunnel. With `ASPNETCORE_ENVIRONMENT=Development` in `.env` also
  the OpenAPI document `http://localhost:3000/openapi/v1.json` and the
  interactive API reference `http://localhost:3000/scalar/v1`. The API runs in
  Production by default because the tunnel makes it public.
- Seq: `http://localhost:5341`
- PostgreSQL: `localhost:5432`, database and user `familynest`

Ports are bound to loopback. This is a local development configuration: Nginx
uses HTTP, Seq has no authentication configured, and no TLS is provided. Do not
expose it directly to the internet. The API sends its logs to Seq as well as
to the console (`docker compose logs api`); Redis is provisioned but not yet
used. Configure production security separately.

In the interactive API reference, sign in through `POST /api/v1/auth/login`,
then use its **Authorize** control with the returned access token to call
protected endpoints. The OpenAPI document describes JWT bearer authentication
and includes example request bodies. The reference UI and OpenAPI document are
available only when the API runs in Development.

Browser clients need CORS. `Cors:AllowedOrigins` lists the permitted origins;
`appsettings.Development.json` allows the Expo web app at
`http://localhost:8081`. CORS is disabled when no origins are configured.
Because the SignalR JavaScript client sends credentials, origins must be
listed explicitly rather than using a wildcard.

## Places and geofences

`GET /api/v1/places?familyId=...` lists a family's places. Any member of the
family may create, update or delete its places; inaccessible families and
places return 404. Creation requires `familyId`, `name`, `latitude`,
`longitude`, and positive `radiusMeters`. Updates replace all fields except
the family. Names are trimmed and limited to 100 characters. Deleting a place
also deletes its associated geofence events. A background worker checks
PostGIS geofence membership every 30 seconds, records enter/exit transitions,
and, when push delivery is enabled, queues alerts for the other family
members' registered devices.

## Push notifications

Authenticated clients register and remove their FCM (Android) or APNs (iOS)
device tokens with `POST /api/v1/notifications/devices` and
`DELETE /api/v1/notifications/devices/{id}`. Registration responses never
include the token. `POST /api/v1/notifications/sos` broadcasts `SOSActivated`
over SignalR and queues a push alert for family members when push delivery is
enabled.

When push delivery is enabled, low-battery alerts are queued on the first
reading at or below the configured threshold (10% by default), and re-arm
after a reading above it. Geofence, low-battery, and SOS notifications are
stored per device and retried with increasing delays after provider failures.
Invalid device tokens are removed.

## Pausing location sharing

`GET /api/v1/location/sharing` returns `paused` and `pausedAt` for the
authenticated user; `PUT /api/v1/location/sharing` with `{"paused": true}` or
`{"paused": false}` changes it. While paused, `POST /api/v1/location/update`
returns 409 and stores nothing, the user is omitted from
`GET /api/v1/location/latest`, and geofence checks skip them. Family member
lists include `isSharingPaused`. Pausing an already paused user does not
broadcast again. Earlier history remains visible to family members.

## Live family updates

Connect an authenticated SignalR client to `/hubs/location` with an access
token. After connecting, invoke `JoinFamily(familyId)` for each family to
subscribe; the server checks membership. Invoke `LeaveFamily(familyId)` to
unsubscribe. Connections are closed when authentication expires. Refresh the
token as needed and rejoin each family after reconnecting.

The server sends these events to subscribed connections:

- `LocationUpdated`: `familyId`, `userId`, `latitude`, `longitude`, `accuracy`,
  `batteryLevel`, and UTC `recordedAt`. Compare timestamps before replacing a
  displayed location: older readings may arrive later.
- `MemberJoined`: `familyId`, `userId`, and UTC `occurredAt`. An existing member
  joining again does not produce another event.
- `SOSActivated`: `familyId`, `userId`, and UTC `occurredAt`.
- `SharingPaused`: `familyId`, `userId`, and UTC `occurredAt` (when sharing
  was paused). There is no resume event; the member's next `LocationUpdated`
  shows that sharing resumed.

Realtime delivery is best effort;
clients should retrieve current locations after reconnecting. Changes are saved
before broadcasting, so a failed broadcast can cause an error response even
though the change was saved. Membership is checked when joining the group; there is no
member-removal workflow or active-connection eviction yet. SignalR groups are
in-memory on one API instance; Redis is not configured as a backplane.

Use TLS in production. SignalR transports may send the access token in the
`access_token` query parameter; prevent query strings and credentials from
being logged by all proxies, error logs, and telemetry. The supplied Nginx
access log omits query strings, but other logs must also be configured safely.

## Android download page

The `downloads` service serves a page at `/download/` on the same public
hostname as the API, where family members download and install the Android
app. It serves the file `downloads/familynest.apk` from the repository folder
on the server (not in git). After building a release APK, publish it from the
development PC with:

```sh
scripts/publish-apk.sh            # mobile/android/.../app-release.apk to mini-pc
```

The new APK is served at once; no container restart is needed. Until an APK
is published, the page says the app is not available yet.
