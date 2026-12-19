# Release checklist – 3 roles
Use a disposable MySQL database first, then a staging copy. Never run migration checks against production.
1. Configure .env.example using test credentials, a random JWT key and actual frontend origin.
2. Run dotnet restore, dotnet build, dotnet test. In the full Flutter project run flutter pub get, flutter analyze, flutter test, flutter build web.
3. Review EF migrations list and idempotent SQL; run database update against empty/staging databases. New migrations add academic organization and nullable settlement reference. Back up before deploying.
4. Verify /health/live and /health/ready. Verify Admin, Teacher, Student and forbidden cross-role requests.
5. Test duplicate registrations, credit limits, schedule/prerequisite rejection, payment callback replay, cash payment, settlement and refund, grades/GPA and graduation.
6. Verify report/Excel/print values and reconciliation including cash against known test data, and try concurrent class decisions/payment callbacks.
7. Follow docs/HUONG_DAN_NANG_CAP_3_ROLE.md for the scenario details and limitations. Do not deploy until the required staging tests pass.
