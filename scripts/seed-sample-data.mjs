#!/usr/bin/env node
// Seeds a local FamilyNest server with a sample family for trying the app.
// Uses only the public API, so it is safe to run repeatedly.
//
//   node scripts/seed-sample-data.mjs [--live] [--url http://localhost:3000]
//
// --live keeps moving one member every few seconds (realtime map updates).
// Environment: FAMILYNEST_URL, SEED_PASSWORD. For local development only:
// the Cloudflare tunnel publishes localhost:3000, so stop it first with
// `docker compose stop cloudflared-map`.

const args = process.argv.slice(2);
const argValue = (name) => {
  const index = args.indexOf(name);
  return index === -1 ? undefined : args[index + 1];
};

const BASE_URL = (
  argValue("--url") ??
  process.env.FAMILYNEST_URL ??
  "http://localhost:3000"
).replace(/\/+$/, "");
// The sample accounts have a well-known password: never create them on a
// server reachable from the internet.
const LOCAL_HOSTS = ["localhost", "127.0.0.1", "[::1]", "10.0.2.2"];
if (!LOCAL_HOSTS.includes(new URL(BASE_URL).hostname)) {
  console.error(
    `Refusing to seed ${BASE_URL}: sample data is for local servers only.`
  );
  process.exit(1);
}
const PASSWORD = process.env.SEED_PASSWORD ?? "FamilyNest!2026";
const LIVE = args.includes("--live");
const FAMILY_NAME = "The Nest";

// Around Tel Aviv. Points are [latitude, longitude].
const PLACES = {
  Home: { latitude: 32.0809, longitude: 34.7806, radiusMeters: 150 },
  School: { latitude: 32.0913, longitude: 34.7887, radiusMeters: 200 },
  Office: { latitude: 32.0718, longitude: 34.7925, radiusMeters: 150 },
  Park: { latitude: 32.0982, longitude: 34.8075, radiusMeters: 400 },
};

// Each member's day: a list of stops; the last one is where they are now.
const MEMBERS = [
  {
    email: "parent@example.com",
    stops: ["Home", "Office", "Office", "Home"],
    battery: [96, 61],
  },
  {
    email: "anna@example.com",
    stops: ["Home", "School", "School", "Park"],
    battery: [100, 54],
  },
  {
    email: "dan@example.com",
    stops: ["Home", "Office", "Park", "Office"],
    battery: [70, 8],
  },
  // Shares a history, then pauses sharing.
  {
    email: "maya@example.com",
    stops: ["Home", "School", "Home"],
    battery: [88, 75],
    pause: true,
  },
];

const HISTORY_HOURS = 8;
const STEP_MINUTES = 10;

async function request(method, path, { token, body } = {}) {
  const response = await fetch(`${BASE_URL}${path}`, {
    method,
    headers: {
      Accept: "application/json",
      ...(body ? { "Content-Type": "application/json" } : {}),
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await response.text();
  const data = text ? JSON.parse(text) : undefined;
  if (!response.ok) {
    const error = new Error(
      `${method} ${path} -> ${response.status} ${text.slice(0, 300)}`
    );
    error.status = response.status;
    throw error;
  }
  return data;
}

async function signIn(email) {
  try {
    await request("POST", "/api/v1/auth/register", {
      body: { email, password: PASSWORD },
    });
    console.log(`  registered ${email}`);
  } catch (error) {
    if (error.status !== 409) throw error;
  }
  const session = await request("POST", "/api/v1/auth/login", {
    body: { email, password: PASSWORD },
  });
  return session.accessToken;
}

/** Points along straight lines between stops, ending now. */
function buildTrack(stops) {
  const coordinates = stops.map((name) => PLACES[name]);
  const steps = (HISTORY_HOURS * 60) / STEP_MINUTES;
  const now = Date.now();
  const points = [];
  for (let i = 0; i <= steps; i++) {
    const progress = (i / steps) * (coordinates.length - 1);
    const leg = Math.min(Math.floor(progress), coordinates.length - 2);
    const t = progress - leg;
    const a = coordinates[leg];
    const b = coordinates[leg + 1];
    // Small jitter so stationary periods look like real GPS readings.
    const jitter = () => (Math.random() - 0.5) * 0.0004;
    points.push({
      latitude: a.latitude + (b.latitude - a.latitude) * t + jitter(),
      longitude: a.longitude + (b.longitude - a.longitude) * t + jitter(),
      recordedAt: new Date(
        now - (steps - i) * STEP_MINUTES * 60_000
      ).toISOString(),
      fraction: i / steps,
    });
  }
  return points;
}

async function ensureFamily(ownerToken) {
  const families = await request("GET", "/api/v1/families", {
    token: ownerToken,
  });
  const existing =
    families.find((family) => family.name === FAMILY_NAME) ?? families[0];
  if (existing) return existing;
  console.log(`  created family "${FAMILY_NAME}"`);
  return request("POST", "/api/v1/families", {
    token: ownerToken,
    body: { name: FAMILY_NAME },
  });
}

async function ensurePlaces(token, familyId) {
  const existing = await request("GET", `/api/v1/places?familyId=${familyId}`, {
    token,
  });
  for (const [name, place] of Object.entries(PLACES)) {
    if (!existing.some((item) => item.name === name)) {
      await request("POST", "/api/v1/places", {
        token,
        body: { familyId, name, ...place },
      });
      console.log(`  added place ${name}`);
    }
  }
}

/** True when the member already has readings from the last hour (an earlier run). */
async function hasRecentHistory(token, familyId, userId) {
  const query = new URLSearchParams({
    familyId,
    userId,
    from: new Date(Date.now() - 60 * 60_000).toISOString(),
    until: new Date().toISOString(),
  });
  const points = await request("GET", `/api/v1/location/history?${query}`, {
    token,
  });
  return points.length > 0;
}

async function uploadTrack(token, member) {
  // Resume sharing first so re-running the script works for paused members.
  await request("PUT", "/api/v1/location/sharing", {
    token,
    body: { paused: false },
  });
  const [batteryStart, batteryEnd] = member.battery;
  for (const point of buildTrack(member.stops)) {
    await request("POST", "/api/v1/location/update", {
      token,
      body: {
        latitude: point.latitude,
        longitude: point.longitude,
        accuracy: 8 + Math.round(Math.random() * 12),
        batteryLevel: Math.round(
          batteryStart + (batteryEnd - batteryStart) * point.fraction
        ),
        recordedAt: point.recordedAt,
      },
    });
  }
  if (member.pause) {
    await request("PUT", "/api/v1/location/sharing", {
      token,
      body: { paused: true },
    });
  }
}

async function live(member, token) {
  const route = ["Park", "School", "Home", "Park"].map((name) => PLACES[name]);
  const stepsPerLeg = 30;
  console.log(
    `\nLive mode: moving ${member.email} every 3 s (Ctrl+C to stop).`
  );
  for (let step = 0; ; step++) {
    const leg = Math.floor(step / stepsPerLeg) % (route.length - 1);
    const t = (step % stepsPerLeg) / stepsPerLeg;
    const a = route[leg];
    const b = route[leg + 1];
    const body = {
      latitude: a.latitude + (b.latitude - a.latitude) * t,
      longitude: a.longitude + (b.longitude - a.longitude) * t,
      accuracy: 6,
      batteryLevel: 54,
      recordedAt: new Date().toISOString(),
    };
    try {
      await request("POST", "/api/v1/location/update", { token, body });
    } catch (error) {
      if (error.status !== 401) throw error;
      token = await signIn(member.email); // access tokens last 15 minutes
      continue;
    }
    await new Promise((resolve) => setTimeout(resolve, 3_000));
  }
}

async function main() {
  console.log(`Seeding ${BASE_URL}`);
  const tokens = new Map();
  for (const member of MEMBERS) {
    tokens.set(member.email, await signIn(member.email));
  }

  const owner = MEMBERS[0].email;
  const family = await ensureFamily(tokens.get(owner));
  for (const member of MEMBERS.slice(1)) {
    if (!family.members.some((item) => item.email === member.email)) {
      const invitation = await request(
        "POST",
        `/api/v1/families/${family.id}/invite`,
        {
          token: tokens.get(owner),
        }
      );
      await request("POST", "/api/v1/families/join", {
        token: tokens.get(member.email),
        body: { token: invitation.token },
      });
      console.log(`  ${member.email} joined`);
    }
  }

  await ensurePlaces(tokens.get(owner), family.id);

  const members = (await ensureFamily(tokens.get(owner))).members;
  for (const member of MEMBERS) {
    const { userId } = members.find((item) => item.email === member.email);
    if (await hasRecentHistory(tokens.get(owner), family.id, userId)) {
      console.log(
        `  ${member.email} already has recent locations; skipping history`
      );
      continue;
    }
    await uploadTrack(tokens.get(member.email), member);
    console.log(
      `  uploaded ${HISTORY_HOURS} h of locations for ${member.email}${
        member.pause ? " (then paused sharing)" : ""
      }`
    );
  }

  console.log(
    `\nDone. Sign in to the app with any of these (password: ${PASSWORD}):`
  );
  for (const member of MEMBERS) console.log(`  ${member.email}`);

  if (LIVE) {
    const mover = MEMBERS[1];
    await live(mover, tokens.get(mover.email));
  }
}

main().catch((error) => {
  console.error(error.message);
  process.exit(1);
});
