# Release checklist V37

Use a disposable MySQL database first, then a separate TiDB staging database. Never run migration checks against production.

1. Copy .env.example to .env and supply test credentials, a random JWT key of at least 32 characters and the actual frontend origin.
2. Run `powershell -ExecutionPolicy Bypass -File scripts/verify-release.ps1 -FlutterProject C:\path\to\full_flutter_project` after merging Frontend/lib into the original Flutter project.
3. Install a compatible EF Core 8 dotnet-ef tool. Set ConnectionStrings__DefaultConnection, Jwt__Key, Jwt__Issuer, Jwt__Audience and Database__ServerVersion in the shell for the test database.
4. Run `dotnet ef migrations list --project SchoolProject.Repositories --startup-project SchoolProject.Web` and `dotnet ef migrations script --idempotent --project SchoolProject.Repositories --startup-project SchoolProject.Web`. Review the SQL, then test `dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web` on an empty test database and a restored staging copy.
5. Verify /health/live and /health/ready. Test login for all four roles and forbidden cross-role requests.
6. Test registration, duplicate registration, credit limits, schedule conflicts, prerequisite rejection, payment callback replay, refund reference duplication, grade finalization, GPA and graduation approval.
7. Verify reconciliation totals against known sandbox transactions. Cash payments are outside the verified scope.
8. Back up production before any deployment. Do not deploy until all checks pass.

No SDK-based checks have been executed in the packaging environment. Frontend contains lib only.
