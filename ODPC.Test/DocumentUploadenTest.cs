using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ODPC.Apis.Odrc;
using ODPC.Authentication;
using ODPC.Features.Documenten;
using ODPC.Features.Documenten.InitialiseerDocument;
using ODPC.Features.Documenten.UploadBestandsdeel;
using ODPC.Features.Publicaties;

namespace ODPC.Test
{
    [TestClass]
    public class DocumentUploadenTest
    {
        private const string UserId = "User-Id-1";

        private static readonly Guid s_publicatie = Guid.NewGuid();
        private static readonly Guid s_docUuid = Guid.NewGuid();
        private static readonly Guid s_partUuid = Guid.NewGuid();
        private static readonly string s_partPath = $"/api/v3/documenten/{s_docUuid}/bestandsdelen/{s_partUuid}";

        private static readonly OdpcUser s_user = new()
        {
            IsLoggedIn = true,
            IsAdmin = false,
            Id = UserId,
            FullName = "Test",
            Roles = []
        };

        private static Publicatie CreatePublicatie(string eigenaar) => new()
        {
            Uuid = s_publicatie,
            OfficieleTitel = "Titel",
            Eigenaar = new Features.Publicaties.Eigenaar { identifier = eigenaar }
        };

        private static PublicatieDocument CreateBestaandDocument(string eigenaar) => new()
        {
            Uuid = s_docUuid,
            OfficieleTitel = "Document",
            Bestandsnaam = "a.pdf",
            Bestandsformaat = "application/pdf",
            Bestandsomvang = 10,
            Eigenaar = new Features.Documenten.Eigenaar { identifier = eigenaar }
        };

        private static PublicatieDocumentUpsert CreateDocument() => new()
        {
            Publicatie = s_publicatie,
            OfficieleTitel = "Document",
            Bestandsnaam = "a.pdf",
            Bestandsformaat = "application/pdf",
            Bestandsomvang = 10
        };

        [TestMethod]
        public async Task Initialiseert_document_in_publicatiebank()
        {
            var bank = new StubPublicatiebankHandler()
                .Respond(HttpMethod.Get, $"/api/v3/publicaties/{s_publicatie}", HttpStatusCode.OK, CreatePublicatie(UserId))
                .Respond(HttpMethod.Post, "/api/v3/documenten", HttpStatusCode.Created, new PublicatieDocument { Uuid = s_docUuid, OfficieleTitel = "Document", Bestandsnaam = "a.pdf", Bestandsformaat = "application/pdf", Bestandsomvang = 10 });

            var result = await new InitialiseerDocumentController(bank.ClientFactory, s_user).Post(CreateDocument(), default);

            var ok = result as OkObjectResult;
            Assert.IsNotNull(ok);
            Assert.AreEqual(s_docUuid, ((PublicatieDocument)ok.Value!).Uuid);
        }

        [TestMethod]
        public async Task Geeft_fout_door_als_initialiseren_door_publicatiebank_faalt()
        {
            var bank = new StubPublicatiebankHandler()
                .Respond(HttpMethod.Get, $"/api/v3/publicaties/{s_publicatie}", HttpStatusCode.OK, CreatePublicatie(UserId))
                .Respond(HttpMethod.Post, "/api/v3/documenten", HttpStatusCode.InternalServerError);

            await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
                new InitialiseerDocumentController(bank.ClientFactory, s_user).Post(CreateDocument(), default));
        }

        [TestMethod]
        public async Task Initialiseert_geen_document_als_gebruiker_geen_eigenaar_van_publicatie_is()
        {
            var bank = new StubPublicatiebankHandler()
                .Respond(HttpMethod.Get, $"/api/v3/publicaties/{s_publicatie}", HttpStatusCode.OK, CreatePublicatie("andere"));

            var result = await new InitialiseerDocumentController(bank.ClientFactory, s_user).Post(CreateDocument(), default);

            Assert.IsInstanceOfType<NotFoundResult>(result);
            Assert.IsFalse(bank.Requests.Any(r => r.Method == HttpMethod.Post));
        }

        [TestMethod]
        public async Task Stuurt_bestandsdeel_door_naar_publicatiebank()
        {
            var bank = new StubPublicatiebankHandler()
                .Respond(HttpMethod.Get, $"/api/v3/documenten/{s_docUuid}", HttpStatusCode.OK, CreateBestaandDocument(UserId))
                .Respond(HttpMethod.Put, s_partPath, HttpStatusCode.NoContent);
            using var client = await CreateUploadClientAsync(bank);

            using var response = await client.PutAsync(s_partPath, new StringContent("inhoud van het bestandsdeel"));

            Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
            var forwarded = bank.Requests.Single(r => r.Method == HttpMethod.Put);
            Assert.AreEqual(HttpMethod.Put, forwarded.Method);
            Assert.AreEqual(s_partPath, forwarded.PathAndQuery);
            Assert.AreEqual("inhoud van het bestandsdeel", forwarded.Body);
        }

        [TestMethod]
        public async Task Meldt_fout_als_publicatiebank_het_bestandsdeel_weigert()
        {
            var bank = new StubPublicatiebankHandler()
                .Respond(HttpMethod.Get, $"/api/v3/documenten/{s_docUuid}", HttpStatusCode.OK, CreateBestaandDocument(UserId))
                .Respond(HttpMethod.Put, s_partPath, HttpStatusCode.InternalServerError);
            using var client = await CreateUploadClientAsync(bank);

            var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.PutAsync(s_partPath, new StringContent("x")));

            Assert.AreEqual(HttpStatusCode.InternalServerError, ex.StatusCode);
        }

        [TestMethod]
        public async Task Stuurt_bestandsdeel_niet_door_als_gebruiker_geen_eigenaar_van_document_is()
        {
            var bank = new StubPublicatiebankHandler()
                .Respond(HttpMethod.Get, $"/api/v3/documenten/{s_docUuid}", HttpStatusCode.OK, CreateBestaandDocument("andere"));
            using var client = await CreateUploadClientAsync(bank);

            using var response = await client.PutAsync(s_partPath, new StringContent("x"));

            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
            Assert.IsFalse(bank.Requests.Any(r => r.Method == HttpMethod.Put));
        }

        private static async Task<HttpClient> CreateUploadClientAsync(StubPublicatiebankHandler bank)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSingleton(bank.ClientFactory);
            builder.Services.AddSingleton(s_user);

            var app = builder.Build();
            UploadBestandsdeelEndpoint.Map(app);
            await app.StartAsync();

            return app.GetTestClient();
        }
    }
}
