# Triply

Triply is a travel-planning project with three codebases in one repository:

- `Triply-next`: a Next.js web client
- `TriplyAPI`: a .NET 9 backend with PostgreSQL persistence
- `Triply-android`: a Kotlin Android client that talks to the same backend

## Repository layout

```text
.
├── Triply-next/
├── TriplyAPI/
└── Triply-android/
```

## Tech stack

- Web: Next.js 16, React 19, TypeScript, Playwright, Vitest
- API: ASP.NET Core on .NET 9, PostgreSQL, EF Core, Dapper, OpenTelemetry
- Android: Kotlin, Jetpack Compose, Gradle

## Local development

### 1. Start PostgreSQL for the API

Create a local env file for the backend:

```bash
cd TriplyAPI
cp .env.example .env
```

Set a local database password in `TriplyAPI/.env`, then start PostgreSQL:

```bash
set -a && source .env && set +a
docker compose -f docker-compose.postgres.yml up -d
```

### 2. Run the API

The API runs on `http://localhost:5170` in the default development profile.

```bash
cd TriplyAPI
set -a && source .env && set +a
dotnet run
```

### 3. Run the web app

The web app defaults to `http://localhost:3000` and talks to the API at `http://localhost:5170`.

```bash
cd Triply-next
npm install
npm run dev
```

If you need to override the API base URL, create `Triply-next/.env.local` with:

```bash
NEXT_PUBLIC_API_BASE=http://localhost:5170
NEXT_PUBLIC_APP_BASE=http://localhost:3000
```

### 4. Run the Android app

The Android app defaults to `http://10.0.2.2:5170` for emulator access to the local API.

Set up your local Android SDK path:

```bash
cd Triply-android
cp local.properties.example local.properties
```

Then build or test with Gradle:

```bash
./gradlew :core-client:test :app:testDebugUnitTest
```

To point the app at a different API host:

```bash
./gradlew -PtriplyApiBase=http://10.0.2.2:5170 :app:assembleDebug
```

## Useful commands

### Web

```bash
cd Triply-next
npm run lint
npm run test:unit
npm run test:pr
```

### API

```bash
cd TriplyAPI
dotnet restore TriplyApi.sln
dotnet build TriplyApi.sln --configuration Release
dotnet test TriplyApi.Tests/TriplyApi.Tests.csproj --filter "Category!=PostgresIntegration"
```

### Android

```bash
cd Triply-android
./gradlew :core-client:test :app:testDebugUnitTest
./gradlew :app:triplyApi36DebugAndroidTest
```

## Optional observability stack

The backend includes an optional local observability stack under `TriplyAPI/`:

```bash
cd TriplyAPI
docker compose -f docker-compose.observability.yml up -d
```

This starts Grafana, Prometheus, Tempo, Loki, and an OpenTelemetry Collector for local inspection.
