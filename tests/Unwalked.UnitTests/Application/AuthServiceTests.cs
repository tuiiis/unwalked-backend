using Unwalked.Application.Auth;
using Unwalked.Application.Errors;
using Unwalked.Domain.Common;
using Unwalked.UnitTests.Fakes;

namespace Unwalked.UnitTests.Application;

public class AuthServiceTests
{
    private const string Password = "long enough secret";

    private InMemoryUserRepository users = null!;
    private RecordingTokenIssuer tokens = null!;
    private StubGoogleIdTokenVerifier google = null!;
    private AuthService service = null!;

    [SetUp]
    public void CreateService()
    {
        users = new InMemoryUserRepository();
        tokens = new RecordingTokenIssuer();
        google = new StubGoogleIdTokenVerifier();
        service = new AuthService(users, new PrefixPasswordHasher(), tokens, google, new FixedClock());
    }

    [Test]
    public async Task Register_StoresNormalizedEmailHashedPasswordAndCreationTime()
    {
        var id = await service.RegisterAsync(" Walker@Example.LT ", Password, CancellationToken.None);

        var stored = users.Users["walker@example.lt"];
        Assert.Multiple(() =>
        {
            Assert.That(stored.Id, Is.EqualTo(id));
            Assert.That(stored.PasswordHash, Is.EqualTo("hashed:" + Password));
            Assert.That(stored.CreatedAt, Is.EqualTo(FixedClock.Default));
        });
    }

    [Test]
    public async Task Register_RejectsSecondAccountWithSameEmail()
    {
        await service.RegisterAsync("walker@example.lt", Password, CancellationToken.None);

        Assert.ThrowsAsync<ConflictException>(() => service.RegisterAsync("WALKER@example.lt", Password, CancellationToken.None));
    }

    [Test]
    public void Register_ValidatesPasswordBeforeStoring()
    {
        Assert.ThrowsAsync<DomainValidationException>(() => service.RegisterAsync("walker@example.lt", "short", CancellationToken.None));
        Assert.That(users.Users, Is.Empty);
    }

    [Test]
    public async Task Login_IssuesTokenForMatchingCredentials()
    {
        var id = await service.RegisterAsync("walker@example.lt", Password, CancellationToken.None);

        var token = await service.LoginAsync(" Walker@Example.lt", Password, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(token.Token, Is.EqualTo($"token-for-{id}"));
            Assert.That(tokens.IssuedFor.Single().Id, Is.EqualTo(id));
        });
    }

    [Test]
    public async Task Login_FailsWithWrongPassword()
    {
        await service.RegisterAsync("walker@example.lt", Password, CancellationToken.None);

        Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync("walker@example.lt", "wrong password!", CancellationToken.None));
        Assert.That(tokens.IssuedFor, Is.Empty);
    }

    [Test]
    public void Login_FailsWithUnknownEmailUsingSameError()
    {
        var error = Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync("nobody@example.lt", Password, CancellationToken.None));

        Assert.That(error!.Message, Is.EqualTo("Email or password is incorrect."));
    }

    [Test]
    public async Task DeleteAccount_RemovesOnlyTheCallersAccount()
    {
        var walker = await service.RegisterAsync("walker@example.lt", Password, CancellationToken.None);
        await service.RegisterAsync("other@example.lt", Password, CancellationToken.None);

        await service.DeleteAccountAsync(walker, CancellationToken.None);

        Assert.That(users.Users.Keys, Is.EquivalentTo(new[] { "other@example.lt" }));
        Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync("walker@example.lt", Password, CancellationToken.None));
    }

    [Test]
    public async Task DeleteAccount_RepeatedForMissingAccountDoesNothing()
    {
        var walker = await service.RegisterAsync("walker@example.lt", Password, CancellationToken.None);
        await service.DeleteAccountAsync(walker, CancellationToken.None);

        Assert.DoesNotThrowAsync(() => service.DeleteAccountAsync(walker, CancellationToken.None));
    }

    [Test]
    public async Task LoginWithGoogle_CreatesTheAccountOnceAndReusesIt()
    {
        google.Identities["first"] = new GoogleIdentity("google-1", "Walker@Example.LT");
        google.Identities["second"] = new GoogleIdentity("google-1", "renamed@example.lt");

        await service.LoginWithGoogleAsync("first", CancellationToken.None);
        await service.LoginWithGoogleAsync("second", CancellationToken.None);

        var stored = users.Users.Single().Value;
        Assert.Multiple(() =>
        {
            Assert.That(stored.Email, Is.EqualTo("walker@example.lt"));
            Assert.That(stored.GoogleSubject, Is.EqualTo("google-1"));
            Assert.That(stored.PasswordHash, Is.Null);
            Assert.That(tokens.IssuedFor.Select(user => user.Id), Is.All.EqualTo(stored.Id));
        });
    }

    [Test]
    public void LoginWithGoogle_RejectsAnInvalidToken()
    {
        Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginWithGoogleAsync("forged", CancellationToken.None));
        Assert.That(users.Users, Is.Empty);
    }

    [Test]
    public async Task LoginWithGoogle_LinksAPasswordAccountAndDropsItsPassword()
    {
        var walker = await service.RegisterAsync("walker@example.lt", Password, CancellationToken.None);
        google.Identities["token"] = new GoogleIdentity("google-1", "Walker@Example.LT");

        await service.LoginWithGoogleAsync("token", CancellationToken.None);

        var stored = users.Users.Single().Value;
        Assert.Multiple(() =>
        {
            Assert.That(stored.Id, Is.EqualTo(walker));
            Assert.That(stored.GoogleSubject, Is.EqualTo("google-1"));
            Assert.That(stored.PasswordHash, Is.Null);
            Assert.That(tokens.IssuedFor.Single().Id, Is.EqualTo(walker));
        });
        Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync("walker@example.lt", Password, CancellationToken.None));
    }

    [Test]
    public async Task LoginWithGoogle_DoesNotRelinkAnEmailOfAnotherGoogleAccount()
    {
        google.Identities["first"] = new GoogleIdentity("google-1", "walker@example.lt");
        google.Identities["second"] = new GoogleIdentity("google-2", "walker@example.lt");
        await service.LoginWithGoogleAsync("first", CancellationToken.None);

        Assert.ThrowsAsync<ConflictException>(() => service.LoginWithGoogleAsync("second", CancellationToken.None));
        Assert.That(users.Users.Single().Value.GoogleSubject, Is.EqualTo("google-1"));
    }

    [Test]
    public async Task Login_FailsForAGoogleAccountWithoutPassword()
    {
        google.Identities["token"] = new GoogleIdentity("google-1", "walker@example.lt");
        await service.LoginWithGoogleAsync("token", CancellationToken.None);

        Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync("walker@example.lt", Password, CancellationToken.None));
    }
}
