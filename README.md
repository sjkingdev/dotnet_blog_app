# Blog app (.NET)

React + Vite, TanStack Router and Query, SASS (BEM), ASP.NET Core 10 minimal API, Dapper, MySQL, JWT, BCrypt.

## You need

- .NET 10 SDK
- Node 20.19+ (22.12+ if on Node 22): check with `node -v`
- Docker Desktop, or a local MySQL 8

## Run it

1. Database (start Docker Desktop first):

       docker compose up -d

   Without Docker, skip that command and run this from the project folder:

       Get-Content .\setup.sql | mysql -u root

2. API (creates the tables itself):

       cd server
       dotnet run

3. Client, in a second terminal:

       cd client
       npm install
       npm run dev

Open http://localhost:5173. If PowerShell blocks `npm` as a script, use `npm.cmd` instead.

## Images

Up to 5 MB (JPG, PNG, GIF, WebP), stored in `server/uploads`. Back that folder up with the database.

## Production notes

The default login (root, empty password) is for local development only.

Set `Jwt__Secret` (32+ characters) and `ConnectionStrings__Blog` as environment variables,
and serve the client and `/api` from one HTTPS origin. Behind a reverse proxy, configure
forwarded headers so the login rate limit sees real client addresses.
