using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Admin.ContactMessages;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ContactMessages;

/// <summary>
/// <c>/{Admin:Path}/messages</c>: contact messages newest first, paging, provider links (hidden providers included), delete.
/// Seed: <see cref="SiteSeed"/> plus a hidden provider (hidden-co); each test adds its own messages.
/// </summary>
public sealed partial class ContactMessagesPageTests : IAsyncLifetime
{
    private static readonly DateTime Received = new(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc);

    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;
    private int _hiddenId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db =>
        {
            SiteSeed.Providers(db);
            db.Providers.Add(new Provider { Name = "Hidden Co", Slug = "hidden-co", IsVisible = false });
        });
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _hiddenId = await _factory.QueryAsync(db =>
            db.Providers.IgnoreQueryFilters().Where(p => p.Slug == "hidden-co").Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string MessagesUrl => _admin.Url("messages");

    // ---- access ----

    [Fact]
    public async Task Get_Anonymous_RedirectsToLogin()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(anonymous.Url("messages"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
    }

    [Fact]
    public async Task Get_SignedIn_HasNoStoreHeader()
    {
        var response = await _admin.GetAsync(MessagesUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task Get_AdminHome_NavLinksMessages() =>
        (await _admin.ReadAsync(_admin.Url())).ShouldContain($"href=\"{MessagesUrl}\">Messages</a>", Case.Sensitive);

    // ---- list ----

    [Fact]
    public async Task Get_NoMessages_ShowsEmptyState()
    {
        var html = await _admin.ReadAsync(MessagesUrl);

        html.ShouldContain("No messages.");
        html.ShouldContain("(0)");
    }

    [Fact]
    public async Task Get_Messages_NewestFirst()
    {
        await SeedMessagesAsync(
            Message("Second", Received.AddHours(1)),
            Message("Oldest", Received),
            Message("Newest", Received.AddDays(1)));

        RowNames(await _admin.ReadAsync(MessagesUrl)).ShouldBe(["Newest", "Second", "Oldest"]);
    }

    [Fact]
    public async Task Get_Message_ShowsDateTopicSenderAndText()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received, ContactTopic.DataCorrection));

        var html = await _admin.ReadAsync(MessagesUrl);

        html.ShouldContain("2026-12-01 09:30");
        html.ShouldContain("Data correction");
        html.ShouldContain("<a href=\"mailto:ann-lee@acme.example\">ann-lee@acme.example</a>", Case.Sensitive);
        html.ShouldContain("Acme Ltd");
        html.ShouldContain("Message from Ann Lee.");
        html.ShouldContain("(1)");
    }

    [Fact]
    public async Task Get_MessageWithMarkup_IsHtmlEncoded()
    {
        await SeedMessagesAsync(Message("Evil", Received) with { Message = "<script>alert(1)</script>" });

        var html = await _admin.ReadAsync(MessagesUrl);

        html.ShouldNotContain("<script>alert(1)</script>");
        html.ShouldContain("&lt;script&gt;alert(1)&lt;/script&gt;", Case.Sensitive);
    }

    [Fact]
    public async Task Get_MessageAboutProvider_LinksProviderAdminPage()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received) with { ProviderId = _alphaId });

        (await _admin.ReadAsync(MessagesUrl)).ShouldContain(
            $"<a href=\"{_admin.Url($"providers/{_alphaId}")}\">Alpha EOR</a>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_MessageAboutHiddenProvider_StillShowsProvider()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received) with { ProviderId = _hiddenId });

        (await _admin.ReadAsync(MessagesUrl)).ShouldContain(
            $"<a href=\"{_admin.Url($"providers/{_hiddenId}")}\">Hidden Co</a>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_ManyMessages_PagesBy50()
    {
        var total = ContactMessagesPageModel.PageSize + 3;
        await SeedMessagesAsync([.. Enumerable.Range(1, total).Select(i => Message($"Sender {i:D3}", Received.AddMinutes(i)))]);

        var first = await _admin.ReadAsync(MessagesUrl);
        var second = await _admin.ReadAsync(MessagesUrl + "?p=2");

        RowNames(first).Count.ShouldBe(ContactMessagesPageModel.PageSize);
        RowNames(first)[0].ShouldBe("Sender 053");
        RowNames(second).ShouldBe(["Sender 003", "Sender 002", "Sender 001"]);
        first.ShouldContain($"href=\"{MessagesUrl}?p=2\"", Case.Sensitive);
        first.ShouldContain("(53)");
    }

    [Theory]
    [InlineData("?p=99")]
    [InlineData("?p=0")]
    [InlineData("?p=-1")]
    public async Task Get_PageOutOfRange_ClampsToExistingPage(string query)
    {
        await SeedMessagesAsync(Message("Ann Lee", Received));

        RowNames(await _admin.ReadAsync(MessagesUrl + query)).ShouldBe(["Ann Lee"]);
    }

    // ---- delete ----

    [Fact]
    public async Task Post_Delete_RemovesOnlyThatMessageAndRedirectsWithNotice()
    {
        await SeedMessagesAsync(Message("Keep", Received), Message("Spam", Received.AddHours(1)));
        var spamId = await IdOfAsync("Spam");

        var response = await _admin.PostFormAsync(DeleteUrl(spamId), [], MessagesUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(MessagesUrl + "?deleted=true");
        (await _factory.QueryAsync(db => db.ContactMessages.Select(m => m.Name).ToListAsync())).ShouldBe(["Keep"]);
    }

    [Fact]
    public async Task Post_DeleteOnSecondPage_RedirectsBackToThatPage()
    {
        await SeedMessagesAsync([.. Enumerable.Range(1, ContactMessagesPageModel.PageSize + 2).Select(i => Message($"Sender {i:D3}", Received.AddMinutes(i)))]);
        var id = await IdOfAsync("Sender 001");

        var response = await _admin.PostFormAsync(DeleteUrl(id, page: 2), [], MessagesUrl);

        AdminClient.Location(response).ShouldBe(MessagesUrl + "?p=2&deleted=true");
    }

    [Fact]
    public async Task Get_AfterDelete_ShowsNotice() =>
        (await _admin.ReadAsync(MessagesUrl + "?deleted=true")).ShouldContain("Message deleted.");

    [Fact]
    public async Task Get_Message_HasDeleteFormForItsId()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received));
        var id = await IdOfAsync("Ann Lee");

        (await _admin.ReadAsync(MessagesUrl)).ShouldContain(
            $"action=\"{MessagesUrl}?handler=Delete&amp;id={id}&amp;p=1\"", Case.Sensitive);
    }

    [Theory]
    [InlineData("?handler=Delete&id=999999")]
    [InlineData("?handler=Delete")]
    public async Task Post_DeleteUnknownOrMissingId_Returns404AndDeletesNothing(string query)
    {
        await SeedMessagesAsync(Message("Ann Lee", Received));

        var response = await _admin.PostFormAsync(MessagesUrl + query, [], MessagesUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task Post_DeleteWithoutAntiforgeryToken_Returns400AndDeletesNothing()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received));

        var response = await _admin.PostRawAsync(DeleteUrl(await IdOfAsync("Ann Lee")), []);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task Post_DeleteAnonymous_RedirectsToLoginAndDeletesNothing()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received));
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.PostRawAsync(anonymous.Url($"messages?handler=Delete&id={await IdOfAsync("Ann Lee")}"), []);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
        (await _factory.QueryAsync(db => db.ContactMessages.CountAsync())).ShouldBe(1);
    }

    // ---- provider deleted ----

    [Fact]
    public async Task DeleteProvider_KeepsItsMessagesWithoutProvider()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received) with { ProviderId = _alphaId });

        var response = await _admin.PostFormAsync(_admin.Url($"providers/{_alphaId}/delete"), []);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var saved = await _factory.QueryAsync(db => db.ContactMessages.AsNoTracking().SingleAsync());
        saved.Name.ShouldBe("Ann Lee");
        saved.ProviderId.ShouldBeNull();
    }

    [Fact]
    public async Task Get_AfterProviderDeleted_ListsMessageWithoutProviderLink()
    {
        await SeedMessagesAsync(Message("Ann Lee", Received) with { ProviderId = _alphaId });
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        var html = await _admin.ReadAsync(MessagesUrl);

        RowNames(html).ShouldBe(["Ann Lee"]);
        html.ShouldNotContain(_admin.Url($"providers/{_alphaId}\""));
    }

    // ---- helpers ----

    private string DeleteUrl(int id, int page = 1) => MessagesUrl + $"?handler=Delete&id={id}&p={page}";

    private static MessageSeed Message(string name, DateTime createdAt, ContactTopic topic = ContactTopic.ListingInquiry) =>
        new(name, createdAt, topic, null, $"Message from {name}.");

    private Task SeedMessagesAsync(params MessageSeed[] messages) =>
        _factory.SeedAsync(db => db.ContactMessages.AddRange(messages.Select(m => new ContactMessage
        {
            Name = m.Name,
            Email = m.Name.ToLowerInvariant().Replace(' ', '-') + "@acme.example",
            Company = "Acme Ltd",
            Topic = m.Topic,
            ProviderId = m.ProviderId,
            Message = m.Message,
            CreatedAt = m.CreatedAt,
        })));

    private Task<int> IdOfAsync(string name) =>
        _factory.QueryAsync(db => db.ContactMessages.Where(m => m.Name == name).Select(m => m.Id).SingleAsync());

    /// <summary>Sender names of the table rows, in order (first line of the "From" cell).</summary>
    private static List<string> RowNames(string html) =>
        SenderCell().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();

    [GeneratedRegex("<td>\\s*([^<\\r\\n]+?)<br>\\s*<a href=\"mailto:")]
    private static partial Regex SenderCell();

    private sealed record MessageSeed(string Name, DateTime CreatedAt, ContactTopic Topic, int? ProviderId, string Message);
}
