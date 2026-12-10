# LeaveFlow

[![CI](https://github.com/Arnobrizwan/LeaveFlow/actions/workflows/ci.yml/badge.svg)](https://github.com/Arnobrizwan/LeaveFlow/actions/workflows/ci.yml)

A small leave-request system built with ASP.NET Core 10 and Angular 22. An employee asks for leave, their manager approves or rejects it, and the balance updates.

I work on ERP systems in C# and Angular at my job. That code belongs to the company, so I built this sample to show how I structure the same stack in public. It is a learning and portfolio project, not a product.

![LeaveFlow screenshot](docs/screenshot.jpg)

## What it does

- Counts working days only. The calendar skips Friday and Saturday (the usual Bangladesh weekend) and any listed holidays.
- Checks each new request: end date after start, at least one working day, no overlap with the employee's pending or approved leave, enough days left.
- Pending requests hold days against the balance, so an employee cannot book the same days twice while waiting.
- Only the employee's manager can approve or reject. Nobody can decide their own request. A rejection needs a note.
- The employee can cancel a pending request, or an approved one that has not started yet.
- Rule failures return ProblemDetails with a stable `code`: 403 for permission, 409 for clashes, 400 for the rest.

## Layout

```
src/LeaveFlow.Domain   Rules only, no framework code: LeaveRequest, LeavePolicy, WorkingCalendar
src/LeaveFlow.Api      Minimal API, EF Core with SQLite, exception handler that maps rule errors to HTTP
tests/LeaveFlow.Tests  xUnit: rule tests, plus API tests that run the real app in memory
web/                   Angular 22 standalone app with signals and reactive forms
```

The tests run the API through `WebApplicationFactory` with an in-memory SQLite database and a fake clock, so the "already started" cancel rule is tested against a fixed date.

## Run it

Needs the .NET 10 SDK and Node 22.22+ or 24.

```bash
dotnet test                                   # 28 tests

cd src/LeaveFlow.Api && dotnet run            # API on http://localhost:5080
cd web && npm ci && npx ng serve              # UI on http://localhost:4200, proxies /api to 5080
```

The database file `leaveflow.db` is created and seeded with four people on first run: one manager and three staff.

## API

| Method | Path | Who |
|---|---|---|
| GET | `/api/employees` | anyone |
| GET | `/api/employees/{id}/balance?year=` | anyone |
| GET | `/api/leave-requests?employeeId=&status=` | anyone |
| POST | `/api/leave-requests` | the employee |
| POST | `/api/leave-requests/{id}/approve` | their manager |
| POST | `/api/leave-requests/{id}/reject` | their manager, with a note |
| POST | `/api/leave-requests/{id}/cancel` | the employee |

## Limits

- There is no real login. The caller says who they are in an `X-Employee-Id` header, and the UI has an "Acting as" picker. A real deployment would read the user from a verified token.
- SQLite with `EnsureCreated` keeps setup to one command. A real system would use migrations and SQL Server or PostgreSQL.
- Holidays are passed in code, not stored or edited in the UI.
- One manager level only. No delegation, half days, or carry-over.
