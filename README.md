# ToDoListAppAPI

[![CI/CD](https://github.com/JulenZZZ/ToDoListAppAPI/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/JulenZZZ/ToDoListAppAPI/actions/workflows/ci-cd.yml)

REST API behind [ToDoListApp](https://to-do-list-app-angular-frontend.vercel.app), a task manager with due dates, a saved task order and accounts. The Angular frontend lives in [ToDoListAppAngularFrontend](https://github.com/JulenZZZ/ToDoListAppAngularFrontend).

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
| `GET` | `/api/account/export` | Everything stored about the user, as `todolistapp-data.json`. |
| `DELETE` | `/api/account` | Deletes the account, its tasks and sessions. Needs `{ password }` (not for demo accounts). |
| `GET` | `/api/tasks/user` | The user's tasks, in their own order (new tasks first). |
| `GET` | `/api/tasks/{id}` | One task. |
| `POST` | `/api/tasks` | Creates a task (`title`, `description`, optional `dueDate`). It starts pending and goes first in the order. |
| `PUT` | `/api/tasks/{id}` | Updates `title`, `description`, `completed` and `dueDate`. |
| `PUT` | `/api/tasks/order` | Saves the order: the body is the list of task ids, first to last. Ids of other users are ignored. |
| `DELETE` | `/api/tasks/{id}` | Deletes the task. |

A task looks like this:

```json
{
  "id": 42,
  "title": "Renew passport",
  "description": "",
  "completed": false,
  "dueDate": "2026-12-24",
  "position": 0,
  "userId": "…"
}
```

- `title`: required, up to 100 characters.
- `description`: may be empty, up to 400 characters.
- `dueDate`: a calendar date (`YYYY-MM-DD`, no time zone) or `null`.
- `position`: set by the API.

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

The tests cover task ownership on delete, due dates, saving an unchanged task and the task order, and, running the whole API in memory, the session cookies, refresh-token rotation, lockout, rate limits, password change and reset, email verification, export and account deletion.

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
