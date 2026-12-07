using System.Net;
using System.Text;
using Ashenfall.Characters;
using Ashenfall.Domain;
using Ashenfall.Inventory;
using Ashenfall.Validation;
using Xunit;

namespace Ashenfall.Tests;

public sealed class AdvancedTransportTests
{
    static readonly Uri Endpoint = new("http://127.0.0.1:49191/");
    const string Token = "synthetic-offline-advanced-token-only";

    sealed class Transport(AdvancedSyntheticStore store) : HttpMessageHandler
    {
        public int Requests;
        public bool LoseReadAfterRejection,OfflineState;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            if(request.Method==HttpMethod.Get&&OfflineState)throw new HttpRequestException("synthetic state read unavailable");
            Assert.Equal(Token, Assert.Single(request.Headers.GetValues("X-Ashenfall-Dev-Token")));
            Assert.Equal(Endpoint.Host, request.RequestUri!.Host);
            try
            {
                object body = request.Method == HttpMethod.Get
                    ? request.RequestUri.AbsolutePath.EndsWith("advanced/state") ? store.Read() : store.Snapshot.Session
                    : await store.Execute(AdvancedCodec.Read<AdvancedCommand>(await request.Content!.ReadAsStringAsync(ct)));
                return new(HttpStatusCode.OK) { Content = new StringContent(AdvancedCodec.Write(body), Encoding.UTF8, "application/json") };
            }
            catch (AdvancedConflictException e)
            {
                if(LoseReadAfterRejection)OfflineState=true;
                return new(HttpStatusCode.Conflict) { Content = new StringContent("{\"code\":\"" + e.Code + "\"}") };
            }
            catch (IOException) { throw new HttpRequestException("synthetic lost acknowledgement"); }
        }
    }

    [Theory][InlineData(false)][InlineData(true)]
    public async Task RejectedOccupiedSocketReconcilesBeforeAcknowledgingAndDoesNotBlockNextAction(bool loseRead)
    {
        var store=new AdvancedSyntheticStore();await store.Execute(AdvancedFixture.Command(store.Snapshot,"insert",AdvancedFixture.StartingSword,AdvancedFixture.StartingGem));
        var transport=new Transport(store);using var http=new HttpClient(transport);var id=store.Snapshot.Session.Character.Id;
        var session=new InventorySession(new PersistedCharacterClient(http),Endpoint,Token,id);Assert.True(await session.InitializeAsync());
        var path=Path.Combine(Path.GetTempPath(),"Ashenfall-rejected-"+Guid.NewGuid().ToString("N"),"pending.json");var journal=new AdvancedJournal(path,Endpoint,id);
        try{
            var request=AdvancedFixture.Command(store.Snapshot,"insert",AdvancedFixture.StartingSword,AdvancedFixture.StartingGem);string before=AdvancedCodec.Hash(store.Snapshot);
            transport.LoseReadAfterRejection=loseRead;Assert.False(await session.AdvancedAsync(journal,request,false));Assert.Equal(before,AdvancedCodec.Hash(store.Snapshot));
            if(loseRead){Assert.Equal(request.OperationId,journal.Load()!.OperationId);transport.LoseReadAfterRejection=transport.OfflineState=false;Assert.False(await session.AdvancedAsync(journal,journal.Load()!,false));}
            Assert.False(File.Exists(path));Assert.Contains("occupied",session.Status);
            Assert.True(await session.AdvancedAsync(journal,AdvancedFixture.Command(store.Snapshot,"rename",AdvancedFixture.StartingSword,name:"Reconciled"),false));
        }finally{if(File.Exists(path))File.Delete(path);if(Directory.Exists(Path.GetDirectoryName(path)))Directory.Delete(Path.GetDirectoryName(path)!);}
    }

    [Fact]
    public async Task JournalRecoversCommittedLostAcknowledgementAcrossClientRestart()
    {
        var store = new AdvancedSyntheticStore();
        using var http = new HttpClient(new Transport(store));
        var id = store.Snapshot.Session.Character.Id;
        var client = new PersistedCharacterClient(http);
        var session = new InventorySession(client, Endpoint, Token, id);
        Assert.True(await session.InitializeAsync());
        await store.Execute(AdvancedFixture.Command(store.Snapshot, "begin"));
        Assert.True(await session.InitializeAsync(true));
        string path = Path.Combine(Path.GetTempPath(), "Ashenfall-advanced-" + Guid.NewGuid().ToString("N"), "pending.json");
        try
        {
            var journal = new AdvancedJournal(path, Endpoint, id);
            var request = AdvancedFixture.Command(store.Snapshot, "defeat");
            store.LoseResponseAfterCommit = true;
            Assert.False(await session.AdvancedAsync(journal, request, false));
            Assert.Equal(request.OperationId, journal.Load()!.OperationId);
            Assert.DoesNotContain(Token, File.ReadAllText(path));
            string committed = AdvancedCodec.Hash(store.Snapshot);
            var restarted = new InventorySession(client, Endpoint, Token, id);
            Assert.True(await restarted.InitializeAsync());
            Assert.True(await restarted.AdvancedAsync(journal, journal.Load()!, false));
            Assert.False(File.Exists(path));
            Assert.Equal(committed, AdvancedCodec.Hash(store.Snapshot));
            Assert.Equal(125, restarted.Game!.State.Character.Values.Experience);
        }
        finally { if (File.Exists(path)) File.Delete(path); Directory.Delete(Path.GetDirectoryName(path)!); }
    }

    [Fact]
    public void JournalRejectsWrongOwnerEndpointAndCorruptionWithoutDeletingEvidence()
    {
        var f = AdvancedFixture.Create();
        string dir = Path.Combine(Path.GetTempPath(), "Ashenfall-advanced-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "pending.json");
        try
        {
            var journal = new AdvancedJournal(path, Endpoint, f.World.Session.Character.Id);
            journal.Save(AdvancedFixture.Command(f.World, "begin"));
            Assert.Throws<InvalidOperationException>(() => new AdvancedJournal(path, Endpoint, Guid.NewGuid()).Load());
            Assert.Throws<InvalidOperationException>(() => new AdvancedJournal(path, new Uri("http://127.0.0.1:49192/"), f.World.Session.Character.Id).Load());
            Assert.Throws<InvalidOperationException>(() => journal.Acknowledge(Guid.NewGuid()));
            File.WriteAllText(path, "{broken");
            Assert.Throws<InvalidOperationException>(() => journal.Load());
            Assert.Equal("{broken", File.ReadAllText(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); if (Directory.Exists(dir)) Directory.Delete(dir); }
    }

    sealed class Fixed(HttpStatusCode code, string payload) : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Requests++; var response = new HttpResponseMessage(code) { Content = new StringContent(payload) }; if ((int)code is >=300 and <=399) response.Headers.Location = new Uri("/unexpected", UriKind.Relative); return Task.FromResult(response); }
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{broken")]
    public async Task MalformedAdvancedStateIsSanitizedAndNotAccepted(string json)
    {
        using var http = new HttpClient(new Fixed(HttpStatusCode.OK, json));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PersistedCharacterClient(http).LoadAdvancedAsync(Endpoint, Token, Guid.NewGuid()));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public async Task DefiniteRejectionAndUnknownServiceOutcomeAreDistinguished(HttpStatusCode status, bool definite)
    {
        using var http = new HttpClient(new Fixed(status, "{}"));
        var f = AdvancedFixture.Create();
        var error = await Assert.ThrowsAsync<AdvancedTransportException>(() => new PersistedCharacterClient(http).SendAdvancedAsync(Endpoint, Token, f.World.Session.Character.Id, AdvancedFixture.Command(f.World, "begin")));
        Assert.Equal(definite, error.Definitive);
    }

    [Fact]
    public async Task TrainingDoesNotSendOrJournalRewardsButAllowsCustomization()
    {
        var store = new AdvancedSyntheticStore { RewardsEnabled = false };
        using var handler = new Transport(store);
        using var http = new HttpClient(handler);
        var session = new InventorySession(new PersistedCharacterClient(http), Endpoint, Token, store.Snapshot.Session.Character.Id);
        Assert.True(await session.InitializeAsync());
        int requests = handler.Requests;
        string dir = Path.Combine(Path.GetTempPath(), "Ashenfall-advanced-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "pending.json");
        var journal = new AdvancedJournal(path, Endpoint, store.Snapshot.Session.Character.Id);
        try
        {
            Assert.False(await session.AdvancedAsync(journal, AdvancedFixture.Command(store.Snapshot, "begin"), true));
            Assert.Equal(requests, handler.Requests); Assert.False(File.Exists(path));
            Assert.True(await session.AdvancedAsync(journal, AdvancedFixture.Command(store.Snapshot, "rename", AdvancedFixture.StartingSword, name: "Training name"), true));
            Assert.Empty(store.Snapshot.Runs); Assert.Equal(100, store.Snapshot.Session.Character.Values.Experience);
        }
        finally { if (File.Exists(path)) File.Delete(path); if (Directory.Exists(dir)) Directory.Delete(dir); }
    }
}
