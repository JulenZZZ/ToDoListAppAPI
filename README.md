# ToDoListAppAPI

[![CI/CD](https://github.com/JulenZZZ/ToDoListAppAPI/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/JulenZZZ/ToDoListAppAPI/actions/workflows/ci-cd.yml)

REST API behind [ToDoListApp](https://to-do-list-app-angular-frontend.vercel.app), a task manager with due dates, a saved task order and accounts. The Angular frontend lives in [ToDoListAppAngularFrontend](https://github.com/JulenZZZ/ToDoListAppAngularFrontend).

## Stack

- ASP.NET Core 9 Web API
- Entity Framework Core 9 with SQL Server (Azure SQL in production)
- ASP.NET Core Identity for accounts, JWT bearer tokens for sessions (1 hour)
- xUnit tests with the EF Core in-memory provider
- Azure App Service, deployed by GitHub Actions

## Endpoints

All task endpoints need an `Authorization: Bearer <token>` header and only ever see the caller's own tasks: another user's task answers `404`, as if it did not exist.

| Method | Route | What it does |
|---|---|---|
| `POST` | `/api/auth/register` | Creates an account (`name`, `email`, `password`). Identity errors come back as a list of `{ code, description }`. |
| `POST` | `/api/auth/login` | Returns `{ token }` for a valid email and password, `401` otherwise. |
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

CORS only allows the deployed frontend. To call the API from a local frontend, add its origin to the `AllowFrontend` policy in `Program.cs` while you work.

## Tests

```powershell
dotnet test ToDoListAppAPI.sln
```

The tests cover task ownership on delete, due dates, saving an unchanged task and the task order.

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
- `ASPNETCORE_ENVIRONMENT` set to `Production`

## License

[MIT](LICENSE.txt)
