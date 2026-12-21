using Klinara.Web.Authorization;
using Klinara.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Klinara.E2E;

public static class E2ETestConfig
{
    public static string BaseUrl =>
        Environment.GetEnvironmentVariable("KLINARA_E2E_BASE_URL") ?? "http://127.0.0.1:5247";

    public static string ClinicSubdomain =>
        Environment.GetEnvironmentVariable("KLINARA_E2E_CLINIC_SUBDOMAIN") ?? "e2e-clinic";

    public static string AdminEmail =>
        Environment.GetEnvironmentVariable("KLINARA_E2E_ADMIN_EMAIL") ?? "e2e-admin@klinara.invalid";

    public static string PatientEmail =>
        Environment.GetEnvironmentVariable("KLINARA_E2E_PATIENT_EMAIL") ?? "e2e-patient@klinara.invalid";
}

public sealed class E2EDataFixture : IAsyncLifetime
{
    private readonly string _connectionString =
        Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
        ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection to an isolated E2E database.");

    public string AdminEmail => E2ETestConfig.AdminEmail;
    public string AdminPassword { get; private set; } = string.Empty;
    public Guid ClinicId { get; private set; }
    public Guid DoctorId { get; private set; }
    public Guid PatientId { get; private set; }
    public string ClinicSubdomain => E2ETestConfig.ClinicSubdomain;
    public const string PatientName = "Paciente E2E";

    public async Task InitializeAsync()
    {
        AdminPassword = Environment.GetEnvironmentVariable("KLINARA_E2E_PASSWORD") ?? GenerateTestPassword();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(_connectionString));
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();

        await RoleSeeder.SeedAsync(provider);
        await SeedE2ERecordsAsync(scope.ServiceProvider);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_connectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    private async Task SeedE2ERecordsAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        var clinic = await context.Clinics.SingleOrDefaultAsync(item => item.Subdomain == ClinicSubdomain);
        if (clinic is null)
        {
            clinic = new Clinic
            {
                Name = "Clínica E2E",
                Subdomain = ClinicSubdomain,
                ContactEmail = "e2e-clinic@klinara.invalid",
                TimeZoneId = "America/Mexico_City",
                IsActive = true
            };
            context.Clinics.Add(clinic);
            await context.SaveChangesAsync();
        }
        ClinicId = clinic.Id;

        var admin = await EnsureUserAsync(userManager, AdminEmail, "Administrador E2E", null, AdminPassword);
        await EnsureRoleAsync(userManager, admin, KlinaraRoles.PlatformAdmin);

        var doctorEmail = $"doctor@{ClinicSubdomain}.invalid";
        var doctor = await EnsureUserAsync(userManager, doctorEmail, "Doctor E2E", ClinicId, AdminPassword);
        await EnsureRoleAsync(userManager, doctor, KlinaraRoles.Doctor);
        DoctorId = doctor.Id;

        var patientUser = await userManager.FindByEmailAsync(E2ETestConfig.PatientEmail);
        if (patientUser is null)
        {
            patientUser = new ApplicationUser
            {
                UserName = E2ETestConfig.PatientEmail,
                Email = E2ETestConfig.PatientEmail,
                EmailConfirmed = true,
                ClinicId = ClinicId,
                IsActive = true
            };
            var createResult = await userManager.CreateAsync(patientUser);
            EnsureSucceeded(createResult, "crear la cuenta de paciente E2E");
        }

        var patient = await context.Patients.SingleOrDefaultAsync(item =>
            item.ClinicId == ClinicId && item.Email == E2ETestConfig.PatientEmail);
        if (patient is null)
        {
            patient = new Patient
            {
                ClinicId = ClinicId,
                FullName = PatientName,
                Email = E2ETestConfig.PatientEmail,
                CreatedByUserId = admin.Id
            };
            context.Patients.Add(patient);
        }
        PatientId = patient.Id;

        if (!await context.DoctorSchedules.AnyAsync(schedule =>
                schedule.ClinicId == ClinicId && schedule.DoctorId == DoctorId))
        {
            for (var day = 0; day <= 6; day++)
            {
                context.DoctorSchedules.Add(new DoctorSchedule
                {
                    ClinicId = ClinicId,
                    DoctorId = DoctorId,
                    DayOfWeek = (DayOfWeek)day,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(18, 0),
                    LunchStart = new TimeOnly(12, 0),
                    LunchEnd = new TimeOnly(13, 0),
                    SlotDurationMinutes = 30,
                    IsActive = true,
                    EffectiveFrom = DateTime.UtcNow.Date.AddYears(-1)
                });
            }
        }

        await context.SaveChangesAsync();
    }

    private async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        Guid? clinicId,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                ClinicId = clinicId,
                IsActive = true,
                MustChangePassword = false
            };
            var createResult = await userManager.CreateAsync(user, password);
            EnsureSucceeded(createResult, $"crear {email}");
            return user;
        }

        user.FullName = fullName;
        user.ClinicId = clinicId;
        user.IsActive = true;
        user.EmailConfirmed = true;
        user.MustChangePassword = false;
        EnsureSucceeded(await userManager.UpdateAsync(user), $"actualizar {email}");

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            EnsureSucceeded(await userManager.ResetPasswordAsync(user, token, password), $"restablecer contraseña E2E de {email}");
        }

        return user;
    }

    private static async Task EnsureRoleAsync(UserManager<ApplicationUser> userManager, ApplicationUser user, string role)
    {
        if (!await userManager.IsInRoleAsync(user, role))
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role), $"asignar el rol {role}");
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"No se pudo {operation}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
    }

    private static string GenerateTestPassword() => $"{Guid.NewGuid():N}Aa1!";
}

[CollectionDefinition("Playwright", DisableParallelization = true)]
public sealed class PlaywrightCollection : ICollectionFixture<PlaywrightFixture>, ICollectionFixture<E2EDataFixture>
{
}

public sealed class PlaywrightFixture : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => Task.CompletedTask;
}
