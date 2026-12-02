# Acquarius Capstorm — Support Ticket Tracker

Senior Full Stack Engineer technical assessment. A small app for a support team to manage tickets.

## Stack

- Backend: C#, ASP.NET Core Web API (.NET 8 or later), Entity Framework Core, SQL Server, xUnit
- Frontend: React, TypeScript

## Layout

- `backend/` — API
- `frontend/` — web app
- `Tasks.md` — phased work list

## Run

Start SQL Server, then the API, then the web app. Use two terminals.

From `backend/`:

```bash
dotnet tool restore
dotnet ef database update --project TicketTracker.Api --startup-project TicketTracker.Api
dotnet run --project TicketTracker.Api --launch-profile https
```

Swagger is at https://localhost:7293/swagger. The web app calls this address through the Vite proxy.

From `frontend/`:

```bash
npm install
npm run dev
```

Open http://localhost:3000.

SQL Server must be running on `localhost,1433` before `database update`. The local development connection string is in `backend/TicketTracker.Api/appsettings.Development.json` (database `TicketTracker`, user `sa`, password `Your_strong_Passw0rd`). That password is for this local database only.

### Docker

From the project root, copy the example env file and start the three containers:

```bash
cp .env.example .env
docker compose up --build
```

The web app is at http://localhost:3000. The API is at http://localhost:8080, and Swagger is at http://localhost:8080/swagger. The API applies the EF Core migrations when it starts. On Apple Silicon the SQL Server image runs as `linux/amd64`.

## Choices

- ASP.NET Core controllers, EF Core, and SQL Server are the stack the assessment fixes. Controllers keep the HTTP shape easy to see in Swagger. EF Core is used with async queries, and the summary counts are `GROUP BY` queries so the database does the counting.
- xUnit with `WebApplicationFactory` runs the real HTTP pipeline. The tests use SQLite in memory because SQL Server is not assumed on a CI agent. The production path is still SQL Server.
- React and TypeScript, with no UI library. The Vite dev server proxies `/tickets` and `/auth` to the API so the browser stays on one origin. The Docker image does the same proxy with nginx.
- Passwords are hashed. A JWT is required to create, update, or delete a ticket. Signup and login are on their own page, and the ticket list is shown only after sign-in.
- JSON is camelCase. Status and priority travel as the strings stored in the database, not as integers.

## What I would improve with more time

- Run the integration tests against SQL Server, not only SQLite.
- Store timestamps as `datetimeoffset`. They are `datetime` UTC today because the SQLite tests cannot order by `datetimeoffset`.
- Move the JWT signing key and the database password out of the repo and into a secret store. The values in this repo are for local use.
- Apply migrations as a deployment step. The compose file migrates on startup, which is fine for one container and a poor fit for several instances of the API.
- Deploy to Azure and record the live URL. That needs an Azure subscription signed in on this machine, which is not set up here.

## Bonus

The suggestion runs in the API, after validation and before the ticket is saved.
The prompt contains only the title and description, and it asks for JSON: `priority` (`low`, `medium`, or `high`) and a one-sentence `summary`.
The call uses one named `HttpClient` with a short timeout, so a slow model cannot hold the request open.
If the call fails, times out, or returns an unknown priority, the ticket is still saved with the priority the user picked and with no summary.
A daily cap per user limits cost.
Ticket text is sent over TLS and is not written to application logs.
The model provider is set so this content is not used for training.
The request does not include the user's email or the auth token.

## Assumptions

- JSON uses camelCase (`createdAt`, `updatedAt`). Status values are `open`, `in_progress`, and `closed`. Priority values are `low`, `medium`, and `high`.
- Timestamps are stored in UTC.
- Title and status and priority are required on create and update. Description is optional.
- The list endpoint takes `status`, `priority`, `search`, `page` (default 1), and `pageSize` (default 20, maximum 100).
- The browser app origin allowed to call the API is `http://localhost:3000`.
- The app opens on a sign-in page. Tickets are shown only after signup or login. Passwords are stored as hashes. The API returns a JWT that expires after 8 hours. Creating, updating, and deleting a ticket requires that token. The signing key in `appsettings.json` is for local use.
