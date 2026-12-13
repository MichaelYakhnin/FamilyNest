using FamilyNest.Application.Auth;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure;
using FamilyNest.Infrastructure.Auth;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyNest.Tests.Infrastructure;

/// <summary>Refresh-token rotation and password reset against real Identity stores.</summary>
public sealed class AuthServicePostgresTests : IAsyncDisposable
{
    private const string Password = "Old-password-123";
    private const string NewPassword = "New-password-456";

    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;
    private readonly IDbContextTransaction? _transaction;
    private readonly IAuthService _auth;
    private readonly ApplicationDbContext _db;
    private readonly string _address = $"{Guid.NewGuid():N}@example.com";

    public AuthServicePostgresTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddFamilyNestInfrastructure(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString
            })
            .Build());
        services.Configure<JwtOptions>(jwt =>
        {
            jwt.Issuer = "test";
            jwt.Audience = "test";
            jwt.SigningKey = "test-signing-key-with-at-least-32-bytes";
        });

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
        _auth = _scope.ServiceProvider.GetRequiredService<IAuthService>();
        _db = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            // Everything a test writes is rolled back.
            _transaction = _db.Database.BeginTransaction();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync();
        }

        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    [PostgresFact]
    public async Task Refresh_AcceptsARotatedTokenWhoseReplacementWasNeverUsed()
    {
        var first = await RegisterAsync();
        var second = await _auth.RefreshAsync(first.RefreshToken, default);
        Assert.NotNull(second);

        // The client never received `second` and retries with `first`.
        _time.Advance(TimeSpan.FromMinutes(5));
        var retried = await _auth.RefreshAsync(first.RefreshToken, default);

        Assert.NotNull(retried);
        Assert.Null(await _auth.RefreshAsync(second.RefreshToken, default));
        Assert.NotNull(await _auth.RefreshAsync(retried.RefreshToken, default));
    }

    [PostgresFact]
    public async Task Refresh_RejectsARotatedTokenOnceItsReplacementWasUsed()
    {
        var first = await RegisterAsync();
        var second = await _auth.RefreshAsync(first.RefreshToken, default);
        Assert.NotNull(await _auth.RefreshAsync(second!.RefreshToken, default));

        Assert.Null(await _auth.RefreshAsync(first.RefreshToken, default));
    }

    [PostgresFact]
    public async Task Refresh_RejectsARotatedTokenAfterTheGracePeriodOrLogout()
    {
        var first = await RegisterAsync();
        var second = await _auth.RefreshAsync(first.RefreshToken, default);
        await _auth.LogoutAsync(second!.RefreshToken, default);
        Assert.Null(await _auth.RefreshAsync(first.RefreshToken, default));

        var other = await LoginAsync(Password);
        Assert.NotNull(await _auth.RefreshAsync(other.RefreshToken, default));
        _time.Advance(AuthService.RotatedTokenGracePeriod + TimeSpan.FromMinutes(1));
        Assert.Null(await _auth.RefreshAsync(other.RefreshToken, default));
    }

    [PostgresFact]
    public async Task Sessions_LastAYearUnlessConfiguredOtherwise()
    {
        var session = await RegisterAsync();

        Assert.Equal(_time.GetUtcNow().AddDays(365), session.RefreshTokenExpiresAt);
    }

    [PostgresFact]
    public async Task ResetCode_IsOnlyForAnotherMemberOfASharedFamily()
    {
        await RegisterAsync();
        var member = await UserIdAsync(_address);
        var parent = await AddUserAsync();
        var stranger = await AddUserAsync();
        await AddFamilyAsync(parent, member);
        await AddFamilyAsync(stranger);

        Assert.Equal(PasswordResetCodeStatus.NotFamilyMember,
            (await _auth.CreatePasswordResetCodeAsync(stranger, member, default)).Status);
        Assert.Equal(PasswordResetCodeStatus.NotFamilyMember,
            (await _auth.CreatePasswordResetCodeAsync(member, member, default)).Status);
        Assert.Equal(PasswordResetCodeStatus.NotFamilyMember,
            (await _auth.CreatePasswordResetCodeAsync(parent, Guid.NewGuid(), default)).Status);

        var created = await _auth.CreatePasswordResetCodeAsync(parent, member, default);
        Assert.Equal(PasswordResetCodeStatus.Created, created.Status);
        Assert.Matches(@"^\d{6}$", created.Code);
        Assert.Equal(_time.GetUtcNow() + PasswordResetCodeProvider.Lifetime, created.ExpiresAt);
    }

    [PostgresFact]
    public async Task ResetPassword_WithTheCode_ChangesPasswordAndEndsOldSessions()
    {
        var oldSession = await RegisterAsync();
        var code = await CreateCodeAsync();

        var result = await _auth.ResetPasswordAsync(_address.ToUpperInvariant(), code, NewPassword, default);

        Assert.NotNull(result.Session);
        Assert.Null(await _auth.LoginAsync(_address, Password, default));
        Assert.NotNull(await _auth.LoginAsync(_address, NewPassword, default));
        Assert.Null(await _auth.RefreshAsync(oldSession.RefreshToken, default));
        // The code works once: the password change invalidates it.
        Assert.True((await _auth.ResetPasswordAsync(_address, code, Password, default)).Rejected);
    }

    [PostgresFact]
    public async Task ResetPassword_KeepsTheCodeWhenThePasswordIsTooWeak()
    {
        await RegisterAsync();
        var code = await CreateCodeAsync();

        var weak = await _auth.ResetPasswordAsync(_address, code, "short", default);
        Assert.False(weak.Rejected);
        Assert.NotEmpty(weak.PasswordErrors);

        Assert.NotNull((await _auth.ResetPasswordAsync(_address, code, NewPassword, default)).Session);
    }

    [PostgresFact]
    public async Task ResetPassword_StopsAcceptingTheCodeAfterTooManyWrongGuesses()
    {
        await RegisterAsync();
        var code = await CreateCodeAsync();
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < PasswordResetCodeProvider.MaxAttempts; i++)
        {
            Assert.True((await _auth.ResetPasswordAsync(_address, wrong, NewPassword, default)).Rejected);
        }

        Assert.True((await _auth.ResetPasswordAsync(_address, code, NewPassword, default)).Rejected);
    }

    [PostgresFact]
    public async Task ResetPassword_RejectsAnExpiredCode()
    {
        await RegisterAsync();
        var code = await CreateCodeAsync();
        _time.Advance(PasswordResetCodeProvider.Lifetime + TimeSpan.FromSeconds(1));

        Assert.True((await _auth.ResetPasswordAsync(_address, code, NewPassword, default)).Rejected);
    }

    [PostgresFact]
    public async Task ResetCode_IsLimitedPerDayAndReplacesTheLastOne()
    {
        await RegisterAsync();
        var member = await UserIdAsync(_address);
        var parent = await AddUserAsync();
        await AddFamilyAsync(parent, member);

        var codes = new List<string>();
        for (var i = 0; i < PasswordResetCodeProvider.MaxCodesPerDay; i++)
        {
            codes.Add((await _auth.CreatePasswordResetCodeAsync(parent, member, default)).Code!);
        }

        Assert.Equal(PasswordResetCodeStatus.TooManyCodes,
            (await _auth.CreatePasswordResetCodeAsync(parent, member, default)).Status);
        if (codes[0] != codes[^1])
        {
            Assert.True((await _auth.ResetPasswordAsync(_address, codes[0], NewPassword, default)).Rejected);
        }

        _time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(PasswordResetCodeStatus.Created,
            (await _auth.CreatePasswordResetCodeAsync(parent, member, default)).Status);
    }

    [PostgresFact]
    public async Task ChangePassword_NeedsTheCurrentPasswordAndEndsOtherSessions()
    {
        var oldSession = await RegisterAsync();
        var userId = await UserIdAsync(_address);

        var wrong = await _auth.ChangePasswordAsync(userId, "Wrong-password-1", NewPassword, default);
        Assert.True(wrong.Rejected);
        var weak = await _auth.ChangePasswordAsync(userId, Password, "short", default);
        Assert.False(weak.Rejected);
        Assert.NotEmpty(weak.PasswordErrors);

        var changed = await _auth.ChangePasswordAsync(userId, Password, NewPassword, default);

        Assert.NotNull(changed.Session);
        Assert.NotNull(await _auth.RefreshAsync(changed.Session.RefreshToken, default));
        Assert.Null(await _auth.RefreshAsync(oldSession.RefreshToken, default));
        Assert.NotNull(await _auth.LoginAsync(_address, NewPassword, default));
    }

    /// <summary>A code for the test user, created by another member of their family.</summary>
    private async Task<string> CreateCodeAsync()
    {
        var member = await UserIdAsync(_address);
        var parent = await AddUserAsync();
        await AddFamilyAsync(parent, member);
        return (await _auth.CreatePasswordResetCodeAsync(parent, member, default)).Code!;
    }

    private async Task<Guid> UserIdAsync(string email) =>
        (await _db.Users.SingleAsync(user => user.Email == email)).Id;

    private async Task<Guid> AddUserAsync()
    {
        var id = Guid.NewGuid();
        _db.Users.Add(new User { Id = id, UserName = id.ToString(), Email = $"{id:N}@example.com" });
        await _db.SaveChangesAsync();
        return id;
    }

    private async Task AddFamilyAsync(params Guid[] members)
    {
        var family = new Family { Id = Guid.NewGuid(), Name = "Test family", CreatedAt = _time.GetUtcNow() };
        _db.Families.Add(family);
        _db.FamilyMembers.AddRange(members.Select(member => new FamilyMember
        {
            FamilyId = family.Id,
            UserId = member,
            JoinedAt = _time.GetUtcNow()
        }));
        await _db.SaveChangesAsync();
    }

    private async Task<AuthSession> RegisterAsync()
    {
        var result = await _auth.RegisterAsync(_address, Password, default);
        return result.Session ?? throw new InvalidOperationException(string.Join("; ", result.Errors));
    }

    private async Task<AuthSession> LoginAsync(string password) =>
        await _auth.LoginAsync(_address, password, default)
        ?? throw new InvalidOperationException("Login failed.");

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
