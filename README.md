# ToDoListAppAPI

[![CI/CD](https://github.com/JulenZZZ/ToDoListAppAPI/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/JulenZZZ/ToDoListAppAPI/actions/workflows/ci-cd.yml)

REST API behind [ToDoListApp](https://www.todolistapp.dev), a task manager with due dates, priorities, labels, subtasks, repeating tasks, statistics and accounts. The Angular frontend lives in [ToDoListAppAngularFrontend](https://github.com/JulenZZZ/ToDoListAppAngularFrontend).

## Stack

- ASP.NET Core 9 Web API
- Entity Framework Core 9 with SQL Server (Azure SQL in production)
- ASP.NET Core Identity for accounts; sessions in HttpOnly cookies: a 15-minute JWT and a 14-day refresh token that changes on every use
- Login lockout (5 wrong passwords, 5 minutes) and per-address rate limits on the auth endpoints
- Email (verification, password reset) through [Resend](https://resend.com), optional
- xUnit tests with the EF Core in-memory provider
- Azure App Service, deployed by GitHub Actions

## Endpoints

The web calls the API through its own origin (Vercel forwards `/api`), so the session cookies are first-party, `Secure`, `HttpOnly` and `SameSite=Strict`: `todo_access` (the JWT, sent to `/api`) and `todo_refresh` (sent only to `/api/auth`). An `Authorization: Bearer <token>` header is still accepted for tools. Every answer has `Cache-Control: no-store`.

Task endpoints only ever see the caller's own tasks: another user's task answers `404`, as if it did not exist.

| Method | Route | What it does |
|---|---|---|
| `GET` | `/api/auth/features` | `{ email }`: whether the server can send emails. |
| `POST` | `/api/auth/register` | Creates an account (`name`, `email`, `password`, optional `language`), signs in and sends the verification email. Identity errors come back as a list of `{ code, description }`. |
| `POST` | `/api/auth/login` | Signs in and returns `{ name, email, emailConfirmed }`. `401 invalid_credentials`, or `429 locked_out` after 5 wrong passwords. |
| `POST` | `/api/auth/demo` | Signs in to a new demo account of its own (optional `language`: `en`, `es`, `pl`) with sample tasks. Demo accounts cannot set a password or verify an email, can be deleted without a password, and are removed 24 hours later. |
| `POST` | `/api/auth/refresh` | Swaps the refresh cookie for new cookies. A used or expired one answers `401`. |
| `POST` | `/api/auth/logout` | Revokes this session and clears the cookies. |
| `GET` | `/api/auth/me` | The signed-in user. |
| `POST` | `/api/auth/forgot-password` | Emails a reset link (valid 3 hours). Always `202`, so it does not reveal which emails have accounts; `503` without email. |
| `POST` | `/api/auth/reset-password` | `userId`, `token`, `newPassword`. Unlocks the account and ends every session. |
| `POST` | `/api/auth/confirm-email` | `userId`, `token` from the verification link. |
| `PUT` | `/api/account/name` | Changes the name. |
| `PUT` | `/api/account/password` | `currentPassword`, `newPassword`. Ends the other sessions. |
| `POST` | `/api/account/verification-email` | Sends the verification email again. |
| `GET` | `/api/account/export` | Everything stored about the user (account, labels, tasks with their checklists, completion history), as `todolistapp-data.json`. |
| `DELETE` | `/api/account` | Deletes the account, its tasks, labels, history and sessions. Needs `{ password }` (not for demo accounts). |
| `GET` | `/api/tasks/user` | The user's tasks, in their own order (new tasks first). |
| `GET` | `/api/tasks/{id}` | One task. |
| `POST` | `/api/tasks` | Creates a task (`title`, `description`, optional `dueDate`, `priority`, `recurrence`, `labelIds`, `subtasks`). It starts pending and goes first in the order. |
| `PUT` | `/api/tasks/{id}` | Updates `title`, `description`, `completed` and `dueDate`; `priority`, `recurrence`, `labelIds` and `subtasks` change only when sent. See [Completing a task](#completing-a-task). |
| `PUT` | `/api/tasks/{taskId}/subtasks/{subtaskId}` | `{ completed }`: ticks or unticks one checklist item. |
| `PUT` | `/api/tasks/order` | Saves the order: the body is the list of task ids, first to last. Ids of other users are ignored. |
| `DELETE` | `/api/tasks/{id}` | Deletes the task (its completions stay in the history). |
| `GET` | `/api/tasks/stats?today=YYYY-MM-DD` | `{ totalCompleted, currentStreak, longestStreak, weeks }`: completions in each of the last 12 weeks (`{ start, count }`, Mondays, this week last) and the streaks of days in a row with something completed. `today` is the user's date. |
| `GET` | `/api/labels` | The user's labels, `{ id, name, color }`, sorted by name. |
| `POST` | `/api/labels` | Creates a label: `name` (up to 30 characters, unique per user) and `color` (`red`, `orange`, `yellow`, `green`, `teal`, `blue`, `purple`, `pink` or `gray`). Up to 50 per user. |
| `PUT` | `/api/labels/{id}` | Renames or recolors a label; its tasks keep it. |
| `DELETE` | `/api/labels/{id}` | Deletes the label and takes it off its tasks. |

A task looks like this:

```json
{
  "id": 42,
  "title": "Renew passport",
  "description": "",
  "completed": false,
  "dueDate": "2026-12-24",
  "position": 0,
  "priority": 3,
  "recurrence": 0,
  "labelIds": [7],
  "subtasks": [
    { "id": 12, "title": "Book an appointment", "completed": true }
  ]
}
```

- `title`: required, up to 100 characters.
- `description`: may be empty, up to 400 characters.
- `dueDate`: a calendar date (`YYYY-MM-DD`, no time zone) or `null`.
- `position`: set by the API.
- `priority`: `0` none, `1` low, `2` medium, `3` high.
- `recurrence`: `0` none, `1` daily, `2` weekdays, `3` weekly, `4` monthly, `5` yearly.
- `labelIds`: up to 10 of the user's own labels; another user's id answers `400 unknown_label`.
- `subtasks`: up to 50, first to last; titles up to 200 characters. On update the list replaces the checklist: items without an `id` are added, items left out are removed, and an id from another task answers `400 unknown_subtask`.

### Completing a task

Every time a task goes from pending to completed the API records the date (the request's `today`, the user's date, trusted within a day of the server's), which feeds `/api/tasks/stats`. Reopening a task takes that completion back, and saving an already completed task again does not count twice.

A repeating task never stays completed: it stays pending, moves its `dueDate` to the next date after today (weekdays skip Saturday and Sunday, months keep their day), and unticks its subtasks. To undo that, send the previous task back with `undoCompletion: true`, which also takes the completion back.

Login, register, refresh and the password endpoints are rate limited per visitor address (`RateLimits:AuthPerMinute`, default 10; `RateLimits:RefreshPerMinute`, default 30), and answer `429` when exceeded.

Swagger UI is available at `/swagger` when running in Development.

## Running it locally

You need the [.NET 9 SDK](https://dotnet.microsoft.com/download) and a SQL Server (LocalDB, Docker or Azure SQL).

1. Store the settings in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), never in `appsettings*.json`:

   ```powershell
   cd ToDoListAppAPI
   dotnet user-secrets set "ConnectionStrings:DatabaseConnection" "<your connection string>"
   dotnet user-secrets set "Jwt:Key" "<a random key of at least 32 characters>"
   dotnet user-secrets set "Jwt:Issuer" "ToDoListAppAPI"
   dotnet user-secrets set "Jwt:Audience" "ToDoListApp"
   ```

2. Create the database and run the API:

   ```powershell
   dotnet tool install --global dotnet-ef --version 9.0.4
   dotnet ef database update
   dotnet run
   ```

Without the `Email:*` settings the API runs with email off. The frontend's `ng serve` forwards `/api` to `https://localhost:7089`, so no CORS change is needed locally.

## Tests

```powershell
dotnet test ToDoListAppAPI.sln
```

The tests cover task ownership on delete, due dates, saving an unchanged task, the task order, priorities and labels, subtasks, the dates of repeating tasks, the weekly statistics and streaks, and, running the whole API in memory, the session cookies, refresh-token rotation, lockout, rate limits, password change and reset, email verification, export and account deletion.

## Database changes

Schema changes are EF Core migrations in `ToDoListAppAPI/Migrations`. After changing a model:

```powershell
dotnet ef migrations add <Name> --project ToDoListAppAPI
```

Commit the migration with the change. The pipeline applies it to production before deploying the new code, so migrations should keep the old code working (add columns, do not rename or drop them in the same release).

## CI/CD

[`.github/workflows/ci-cd.yml`](.github/workflows/ci-cd.yml):

- **Every push and pull request:** restore, build and run the tests.
- **Pushes to `master`** (and manual runs), in the `production` environment:
  1. Publish the API, without any local `appsettings` file.
  2. Sign in to Azure with OpenID Connect. No password is stored: GitHub's token is trusted only for this repository's `production` environment, and the identity can only manage this App Service.
  3. Apply pending migrations. Azure SQL only accepts connections from Azure, so a self-contained migration bundle runs inside the App Service with the connection string it already holds, and is deleted afterwards. The log shows only the migration names.
  4. Deploy the zip and check that the API answers.

The `production` environment needs three secrets: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`.

## Production settings

The App Service holds the settings; none are in the repository:

- Connection string `DatabaseConnection` (type SQLAzure)
- App settings `Jwt__Key`, `Jwt__Issuer` and `Jwt__Audience`
- For email (optional): `Email__ResendApiKey` and `Email__From` (an address on a domain verified in Resend, e.g. `ToDoListApp <no-reply@your-domain>`); `Email__AppUrl` if the web is not at the default address
- `ASPNETCORE_ENVIRONMENT` set to `Production`

## License

[MIT](LICENSE.txt)
