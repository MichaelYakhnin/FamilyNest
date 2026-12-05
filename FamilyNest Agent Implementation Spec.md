# FamilyNest Agent Implementation Specification

## Purpose

This document is optimized for autonomous coding agents (Copilot Agent, Claude Code, Cursor Agent, Cline, OpenHands).

Agents should execute tasks sequentially.
No task should introduce functionality not defined in this specification.

---

# Technical Baseline

## Backend

Framework:
- ASP.NET Core 9
- C# 13

Patterns:
- Clean Architecture
- Vertical Slice Architecture
- CQRS Lite
- Repository-free EF Core

Packages:
- Microsoft.AspNetCore.Identity.EntityFrameworkCore
- Npgsql.EntityFrameworkCore.PostgreSQL
- NetTopologySuite
- FluentValidation
- Asp.Versioning.Http
- Serilog.AspNetCore
- OpenTelemetry

---

## Mobile

Framework:
- React Native
- TypeScript

Packages:
- @react-navigation/native
- @tanstack/react-query
- zustand
- axios
- @maplibre/maplibre-react-native (OpenStreetMap-based tiles, e.g. OpenFreeMap; no API key)
- react-native-background-geolocation
- react-native-keychain
- react-native-push-notification

---

# Repository Layout

```text
familynest/

backend/
  FamilyNest.Api/
  FamilyNest.Application/
  FamilyNest.Domain/
  FamilyNest.Infrastructure/
  FamilyNest.Contracts/
  FamilyNest.Tests/

mobile/

infra/
  docker/
  nginx/
  monitoring/

.docs/
```

---

# Backend Tasks

## TASK-001

Create solution.

Commands:

```bash
mkdir backend
cd backend

dotnet new sln
```

Create projects:

```bash
dotnet new webapi
dotnet new classlib
dotnet new xunit
```

Acceptance:

- Solution builds.
- No warnings.

---

## TASK-002

Configure PostgreSQL.

Create:

```text
ApplicationDbContext
DesignTimeDbContextFactory
```

Enable:

```text
PostGIS
NetTopologySuite
```

Acceptance:

```bash
dotnet ef migrations add Initial
```

works.

---

## TASK-003

Implement ASP.NET Identity.

Features:

- Register
- Login
- Refresh token
- Logout
- Email verification placeholder

Endpoints:

```http
POST /api/v1/auth/register
POST /api/v1/auth/login
POST /api/v1/auth/refresh
POST /api/v1/auth/logout
```

Acceptance:

JWT authentication operational.

---

## TASK-004

Create domain entities.

Entities:

```text
User
Family
FamilyMember
LocationSnapshot
Place
GeofenceEvent
RefreshToken
```

Rules:

User can belong to many families.

MVP UI only allows one.

---

## TASK-005

Create family module.

Endpoints:

```http
POST /api/v1/families
GET  /api/v1/families
POST /api/v1/families/{id}/invite
POST /api/v1/families/join
```

Acceptance:

User can:

- Create family
- Join family
- View members

---

## TASK-006

Invitation System.

Create:

```text
FamilyInvitation
```

Fields:

```text
Token
FamilyId
ExpiresAt
```

TTL:

```text
72 hours
```

---

## TASK-007

Location ingestion endpoint.

Endpoint:

```http
POST /api/v1/location/update
```

Payload:

```json
{
  "latitude":32.11,
  "longitude":34.89,
  "accuracy":10,
  "batteryLevel":83,
  "recordedAt":"timestamp"
}
```

Validation:

Latitude range.
Longitude range.

Acceptance:

Location stored.

---

## TASK-008

Latest family locations query.

Endpoint:

```http
GET /api/v1/location/latest
```

Returns:

Latest point per family member.

---

## TASK-009

Location history query.

Endpoint:

```http
GET /api/v1/location/history
```

Parameters:

```text
userId
from
until
```

Limit:

```text
24 hours MVP
```

---

## TASK-010

SignalR Hub.

Hub:

```text
LocationHub
```

Groups:

```text
family-{familyId}
```

Messages:

```text
LocationUpdated
SharingPaused
MemberJoined
SOSActivated
```

Acceptance:

Location updates visible within 5 seconds.

---

## TASK-011

Places Module.

CRUD:

```http
GET /api/v1/places
POST /api/v1/places
PUT /api/v1/places/{id}
DELETE /api/v1/places/{id}
```

---

## TASK-012

Geofence Engine.

Checks:

```sql
ST_DWithin
```

Events:

```text
Entered
Exited
```

Execution:

Background service every 30 seconds.

---

## TASK-013

Notification Service.

Providers:

```text
FCM
APNs
```

Notification Types:

```text
EnteredPlace
ExitedPlace
LowBattery
SOS
```

---

## TASK-014

OpenAPI.

Requirements:

- Swagger UI
- JWT support
- Example requests

---

# Mobile Tasks

## TASK-101

Bootstrap React Native project.

Configure:

```text
TypeScript
ESLint
Prettier
```

---

## TASK-102

Create navigation.

Tabs:

```text
Map
Places
Settings
```

---

## TASK-103

Authentication screens.

Screens:

```text
Login
Register
ForgotPassword
```

---

## TASK-104

Secure storage.

Use:

```text
react-native-keychain
```

Store:

```text
Access Token
Refresh Token
```

---

## TASK-105

API client.

Use:

```text
Axios
```

Features:

- Authorization header
- Auto refresh token
- Retry strategy

---

## TASK-106

Map Screen.

Requirements:

- Current user marker
- Family member markers
- Auto refresh
- Follow mode

---

## TASK-107

Member Details Screen.

Display:

- Avatar
- Battery
- Last update
- Timeline

---

## TASK-108

Background Location.

Requirements:

Android:
- Foreground service

iOS:
- Background location mode

Upload Rules:

```text
Distance > 50m
OR
5 minutes elapsed
```

---

## TASK-109

SignalR client.

Consume:

```text
LocationUpdated
SharingPaused
```

Update map instantly.

---

## TASK-110

Places UI.

Features:

- Create place
- Edit place
- Delete place
- Select on map

---

## TASK-111

Push Notifications.

Handle:

```text
Foreground
Background
Terminated
```

---

## TASK-112

Settings Screen.

Fields:

- Server URL
- Share Location Toggle
- Notification Settings
- Logout

---

# Non-Functional Requirements

Availability:

```text
99%+
```

Map Update Latency:

```text
<5 seconds
```

API Response Target:

```text
<300ms
```

Maximum Family Size MVP:

```text
20 members
```

---

# Docker Compose

Services:

```yaml
api
postgres
redis
nginx
seq
prometheus
grafana
```

---

# Definition Of Done

A task is complete when:

- Code compiles
- Tests pass
- OpenAPI updated
- Logging added
- Errors handled
- Authentication enforced
- PR created

---

# Final MVP Release Checklist

Authentication ✅
Family management ✅
Invitations ✅
Location upload ✅
Realtime map ✅
Background tracking ✅
SignalR ✅
Places ✅
Geofences ✅
Push notifications ✅
Settings ✅
Docker deployment ✅
Monitoring ✅
