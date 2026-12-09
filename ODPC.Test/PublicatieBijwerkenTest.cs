using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ODPC.Authentication;
using ODPC.Features.Publicaties;
using ODPC.Features.Publicaties.PublicatieBijwerken;

namespace ODPC.Test
{
    [TestClass]
    public class PublicatieBijwerkenTest
    {
        private const string UserId = "User-Id-1";

        private static readonly Guid s_uuid = Guid.NewGuid();
        private static readonly string s_url = $"/api/v3/publicaties/{s_uuid}";
        private static readonly Guid s_groep = Guid.NewGuid();
        private static readonly Guid s_andereGroep = Guid.NewGuid();

        private static readonly OdpcUser s_user = new()
        {
            IsLoggedIn = true,
            IsAdmin = false,
            Id = UserId,
            FullName = "Test",
            Roles = []
        };

        private static Publicatie Create(string status, Guid? groep = null, string? eigenaar = null) => new()
        {
            Uuid = s_uuid,
            OfficieleTitel = "Titel",
            Publicatiestatus = status,
            EigenaarGroep = new EigenaarGroep { identifier = (groep ?? s_groep).ToString(), weergaveNaam = "Groep" },
            Eigenaar = eigenaar == null ? null : new Eigenaar { identifier = eigenaar, weergaveNaam = eigenaar }
        };

        private static async Task<(IActionResult Result, StubPublicatiebankHandler Bank)> PutAsync(
            Action<StubPublicatiebankHandler> setup, Publicatie? publicatie = null, params Guid[] gebruikersgroepen)
        {
            using var context = InMemoryDatabase.GetDbContext();
            var bank = new StubPublicatiebankHandler();
            setup(bank);

            var groepService = new StubGebruikersgroepService([], gebruikersgroepen: gebruikersgroepen.Length == 0 ? [s_groep] : gebruikersgroepen);
            var controller = new PublicatieBijwerkenController(context, bank.ClientFactory, groepService, s_user);
            var result = await controller.Put(s_uuid, publicatie ?? Create("gepubliceerd"), default);

            return (result, bank);
        }

        [TestMethod]
        public async Task Publiceert_publicatie_via_publicatiebank()
        {
            var (result, bank) = await PutAsync(b => b
                .Respond(HttpMethod.Get, s_url, HttpStatusCode.OK, Create("concept"))
                .Respond(HttpMethod.Put, s_url, HttpStatusCode.OK, Create("gepubliceerd")));

            var ok = result as OkObjectResult;
            Assert.IsNotNull(ok);
            Assert.AreEqual("gepubliceerd", ((Publicatie)ok.Value!).Publicatiestatus);

            var put = bank.Requests.Single(r => r.Method == HttpMethod.Put);
            StringAssert.Contains(put.Body, "gepubliceerd");
        }

        [TestMethod]
        public async Task Geeft_502_als_publicatie_niet_opgehaald_kan_worden()
        {
            var (result, bank) = await PutAsync(b => b.Respond(HttpMethod.Get, s_url, HttpStatusCode.InternalServerError));

            Assert.AreEqual(502, (result as StatusCodeResult)?.StatusCode);
            Assert.IsFalse(bank.Requests.Any(r => r.Method == HttpMethod.Put));
        }

        [TestMethod]
        public async Task Wijzigt_niets_als_gebruiker_niet_in_eigenaargroep_van_bestaande_publicatie_zit()
        {
            var (result, bank) = await PutAsync(
                b => b.Respond(HttpMethod.Get, s_url, HttpStatusCode.OK, Create("concept", s_andereGroep)));

            Assert.IsInstanceOfType<NotFoundResult>(result);
            Assert.IsFalse(bank.Requests.Any(r => r.Method == HttpMethod.Put));
        }

        [TestMethod]
        public async Task Weigert_eigenaargroep_waar_gebruiker_niet_in_zit_zonder_publicatiebank_aan_te_roepen()
        {
            var (result, bank) = await PutAsync(_ => { }, Create("gepubliceerd", s_andereGroep));

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            Assert.AreEqual(0, bank.Requests.Count);
        }

        [TestMethod]
        public async Task Zet_ingelogde_gebruiker_als_eigenaar_ongeacht_meegestuurde_eigenaar()
        {
            var (_, bank) = await PutAsync(b => b
                .Respond(HttpMethod.Get, s_url, HttpStatusCode.OK, Create("concept", eigenaar: "vorige"))
                .Respond(HttpMethod.Put, s_url, HttpStatusCode.OK, Create("gepubliceerd")),
                Create("gepubliceerd", eigenaar: "andere"));

            var put = JsonSerializer.Deserialize<Publicatie>(bank.Requests.Single(r => r.Method == HttpMethod.Put).Body!, JsonSerializerOptions.Web);
            Assert.AreEqual(UserId, put?.Eigenaar?.identifier);
            Assert.AreEqual("Test", put?.Eigenaar?.weergaveNaam);
        }

        [TestMethod]
        public async Task Geeft_fout_door_als_publiceren_door_publicatiebank_faalt()
        {
            var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => PutAsync(b => b
                .Respond(HttpMethod.Get, s_url, HttpStatusCode.OK, Create("concept"))
                .Respond(HttpMethod.Put, s_url, HttpStatusCode.BadGateway)));

            Assert.AreEqual(HttpStatusCode.BadGateway, ex.StatusCode);
        }
    }
}
