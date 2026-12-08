# EOR Provider

Fast, neutral one-page comparison of Employer of Record (EOR) providers.

- Stack: .NET 10 · ASP.NET Core minimal APIs · vertical slices · EF Core + SQLite
- Hosting: one DigitalOcean droplet behind Cloudflare. Setup: [deploy/README.md](deploy/README.md)
- Working on it (humans and Claude): [CLAUDE.md](CLAUDE.md)

```bash
dotnet build EorProvider.slnx
dotnet test --solution EorProvider.slnx   # local only, required before every PR
dotnet run --project src/EorProvider.Api  # http://localhost:5080
```
