using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ODPC.Authentication;
using ODPC.Features.Publicaties;
using ODPC.Features.Publicaties.PublicatieRegistreren;

namespace ODPC.Test
{
    [TestClass]
    public class PublicatieRegistrerenTest
    {
        private static readonly string s_organisatie = Guid.NewGuid().ToString();
        private static readonly string s_categorie = Guid.NewGuid().ToString();
        private static readonly Guid s_groep = Guid.NewGuid();

        private static readonly OdpcUser s_user = new()
        {
            IsLoggedIn = true,
            IsAdmin = false,
            Id = "User-Id-1",
            FullName = "Test",
            Roles = []
        };

        private static Publicatie CreatePublicatie() => new()
        {
            OfficieleTitel = "Titel",
            Publisher = s_organisatie,
            InformatieCategorieen = [s_categorie],
            EigenaarGroep = new EigenaarGroep { identifier = s_groep.ToString(), weergaveNaam = "Groep" }
        };

        private static PublicatieRegistrerenController CreateController(StubPublicatiebankHandler bank, params string[] toegestaan) =>
            new(bank.ClientFactory, new StubGebruikersgroepService(toegestaan, gebruikersgroepen: [s_groep]), s_user);

        [TestMethod]
        public async Task Registreert_publicatie_in_publicatiebank()
        {
            var created = new Publicatie { Uuid = Guid.NewGuid(), OfficieleTitel = "Titel" };
            var bank = new StubPublicatiebankHandler().Respond(HttpMethod.Post, "/api/v3/publicaties", HttpStatusCode.Created, created);

            var result = await CreateController(bank, s_organisatie, s_categorie).Post(CreatePublicatie(), default);

            var ok = result as OkObjectResult;
            Assert.IsNotNull(ok);
            Assert.AreEqual(created.Uuid, ((Publicatie)ok.Value!).Uuid);
            Assert.AreEqual(1, bank.Requests.Count);
            StringAssert.Contains(bank.Requests[0].Body, "Titel");
        }

        [TestMethod]
        public async Task Weigert_publicatie_zonder_eigenaargroep_zonder_publicatiebank_aan_te_roepen()
        {
            var bank = new StubPublicatiebankHandler();
            var publicatie = CreatePublicatie();
            publicatie.EigenaarGroep = null;

            var result = await CreateController(bank, s_organisatie, s_categorie).Post(publicatie, default);

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            Assert.AreEqual(0, bank.Requests.Count);
        }

        [TestMethod]
        public async Task Weigert_niet_geautoriseerde_informatiecategorie_zonder_publicatiebank_aan_te_roepen()
        {
            var bank = new StubPublicatiebankHandler();

            var result = await CreateController(bank, s_organisatie).Post(CreatePublicatie(), default);

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            Assert.AreEqual(0, bank.Requests.Count);
        }

        [TestMethod]
        public async Task Weigert_eigenaargroep_waar_gebruiker_niet_in_zit_zonder_publicatiebank_aan_te_roepen()
        {
            var bank = new StubPublicatiebankHandler();
            var publicatie = CreatePublicatie();
            publicatie.EigenaarGroep = new EigenaarGroep { identifier = Guid.NewGuid().ToString(), weergaveNaam = "Andere groep" };

            var result = await CreateController(bank, s_organisatie, s_categorie).Post(publicatie, default);

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            Assert.AreEqual(0, bank.Requests.Count);
        }

        [TestMethod]
        public async Task Zet_ingelogde_gebruiker_als_eigenaar_ongeacht_meegestuurde_eigenaar()
        {
            var bank = new StubPublicatiebankHandler().Respond(HttpMethod.Post, "/api/v3/publicaties", HttpStatusCode.Created, new Publicatie { Uuid = Guid.NewGuid(), OfficieleTitel = "Titel" });
            var publicatie = CreatePublicatie();
            publicatie.Eigenaar = new Eigenaar { identifier = "andere", weergaveNaam = "Andere" };

            await CreateController(bank, s_organisatie, s_categorie).Post(publicatie, default);

            var post = JsonSerializer.Deserialize<Publicatie>(bank.Requests.Single().Body!, JsonSerializerOptions.Web);
            Assert.AreEqual(s_user.Id, post?.Eigenaar?.identifier);
            Assert.AreEqual(s_user.FullName, post?.Eigenaar?.weergaveNaam);
        }

        [TestMethod]
        public async Task Geeft_fout_door_als_publicatiebank_faalt()
        {
            var bank = new StubPublicatiebankHandler().Respond(HttpMethod.Post, "/api/v3/publicaties", HttpStatusCode.InternalServerError);

            var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
                CreateController(bank, s_organisatie, s_categorie).Post(CreatePublicatie(), default));

            Assert.AreEqual(HttpStatusCode.InternalServerError, ex.StatusCode);
        }
    }
}
