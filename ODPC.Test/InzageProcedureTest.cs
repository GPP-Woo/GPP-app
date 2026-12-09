using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Authentication;
using ODPC.Features.InzageProcedures;
using ODPC.Features.InzageProcedures.InzageProcedureAanmaken;
using ODPC.Features.InzageProcedures.InzageProcedureBijwerken;
using ODPC.Features.InzageProcedures.InzageProcedureOverzicht;
using ODPC.Features.InzageProcedures.InzageProcedureVerwijderen;
using ODPC.Features.Publicaties;

namespace ODPC.Test
{
    [TestClass]
    public class InzageProcedureTest
    {
        private const string UserId = "User-Id-1";
        private const string InzageUrl = "/api/v3/inzageprocedure";

        private static readonly Guid s_publicatie = Guid.NewGuid();
        private static readonly Guid s_anderePublicatie = Guid.NewGuid();
        private static readonly Guid s_inzage = Guid.NewGuid();
        private static readonly Guid s_groep = Guid.NewGuid();
        private static readonly Guid s_andereGroep = Guid.NewGuid();
        private static readonly string s_publicatieUrl = $"/api/v3/publicaties/{s_publicatie}";
        private static readonly string s_inzageUrl = $"{InzageUrl}/{s_inzage}";
        private static readonly DateTimeOffset s_gepubliceerdOp = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

        private static readonly OdpcUser s_user = new()
        {
            IsLoggedIn = true,
            IsAdmin = false,
            Id = UserId,
            FullName = "Test",
            Roles = []
        };

        private static Publicatie CreatePublicatie(Guid? groep = null, string? eigenaar = null, bool zonderGroep = false) => new()
        {
            Uuid = s_publicatie,
            OfficieleTitel = "Titel",
            Publicatiestatus = "gepubliceerd",
            GepubliceerdOp = s_gepubliceerdOp,
            EigenaarGroep = zonderGroep ? null : new EigenaarGroep { identifier = (groep ?? s_groep).ToString(), weergaveNaam = "Groep" },
            Eigenaar = eigenaar == null ? null : new Eigenaar { identifier = eigenaar, weergaveNaam = eigenaar }
        };

        private static InzageProcedure CreateInzage(
            string rechtsmiddel = BeschikbaarRechtsmiddel.Zienswijze,
            string? urlReactieformulier = null,
            DateOnly? begin = null,
            DateOnly? einde = null,
            Guid? publicatie = null) => new()
        {
            Uuid = s_inzage,
            Publicatie = publicatie ?? s_publicatie,
            Toelichting = "Toelichting",
            BeschikbaarRechtsmiddel = rechtsmiddel,
            UrlReactieformulier = urlReactieformulier,
            DatumBeginInzagetermijn = begin ?? new DateOnly(2026, 6, 1),
            DatumEindeInzagetermijn = einde ?? new DateOnly(2026, 7, 1)
        };

        private static StubGebruikersgroepService Groepen(bool isGeautoriseerdVoorInzageProcedure = true, Guid? groepUitOdpc = null) =>
            new([], gebruikersgroepen: [s_groep], isGeautoriseerdVoorInzageProcedure: isGeautoriseerdVoorInzageProcedure,
                eigenaarGroepUitOdpc: groepUitOdpc == null ? null : new EigenaarGroep { identifier = groepUitOdpc.ToString(), weergaveNaam = "Groep" });

        private static InzageProcedure? Sent(StubPublicatiebankHandler bank, HttpMethod method) =>
            JsonSerializer.Deserialize<InzageProcedure>(bank.Requests.Single(r => r.Method == method).Body!, JsonSerializerOptions.Web);

        private static string? SentRaw(StubPublicatiebankHandler bank, HttpMethod method) =>
            bank.Requests.Single(r => r.Method == method).Body;

        private static Task<IActionResult> PostAsync(StubPublicatiebankHandler bank, InzageProcedure inzage, bool isGeautoriseerd = true, Guid? groepUitOdpc = null) =>
            new InzageProcedureAanmakenController(bank.ClientFactory, Groepen(isGeautoriseerd, groepUitOdpc)).Post(inzage, default);

        private static Task<IActionResult> PutAsync(StubPublicatiebankHandler bank, InzageProcedure inzage, bool isGeautoriseerd = true) =>
            new InzageProcedureBijwerkenController(bank.ClientFactory, Groepen(isGeautoriseerd)).Put(s_inzage, inzage, default);

        private static StubPublicatiebankHandler BankMetPublicatie(Publicatie? publicatie = null) =>
            new StubPublicatiebankHandler().Respond(HttpMethod.Get, s_publicatieUrl, HttpStatusCode.OK, publicatie ?? CreatePublicatie());

        private static void AssertGeenWijziging(StubPublicatiebankHandler bank) =>
            Assert.IsFalse(bank.Requests.Any(r => r.Method != HttpMethod.Get));

        // Aanmaken

        [TestMethod]
        public async Task Aanmaken_registreert_inzageprocedure_bij_publicatiebank()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Post, InzageUrl, HttpStatusCode.Created, CreateInzage());

            var result = await PostAsync(bank, CreateInzage(urlReactieformulier: "https://genegeerd.example"));

            Assert.IsInstanceOfType<OkObjectResult>(result);
            Assert.AreEqual(s_publicatie, Sent(bank, HttpMethod.Post)?.Publicatie);
            // bij zienswijze/bezwaar leidt de publicatiebank de url zelf af
            Assert.IsFalse(SentRaw(bank, HttpMethod.Post)!.Contains("urlReactieformulier"));
        }

        [TestMethod]
        public async Task Aanmaken_stuurt_lege_url_reactieformulier_bij_ander_zonder_url()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Post, InzageUrl, HttpStatusCode.Created, CreateInzage());

            await PostAsync(bank, CreateInzage(BeschikbaarRechtsmiddel.Ander));

            Assert.AreEqual("", Sent(bank, HttpMethod.Post)?.UrlReactieformulier);
        }

        [TestMethod]
        public async Task Aanmaken_behoudt_url_reactieformulier_bij_ander()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Post, InzageUrl, HttpStatusCode.Created, CreateInzage());

            await PostAsync(bank, CreateInzage(BeschikbaarRechtsmiddel.Ander, "https://reageer.example/formulier"));

            Assert.AreEqual("https://reageer.example/formulier", Sent(bank, HttpMethod.Post)?.UrlReactieformulier);
        }

        [TestMethod]
        public async Task Aanmaken_weigert_als_eigenaargroep_niet_geautoriseerd_is_voor_inzageprocedure()
        {
            var bank = BankMetPublicatie();

            var result = await PostAsync(bank, CreateInzage(), isGeautoriseerd: false);

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Aanmaken_gebruikt_eigenaargroep_uit_odpc_als_publicatie_geen_groep_heeft()
        {
            var bank = BankMetPublicatie(CreatePublicatie(zonderGroep: true))
                .Respond(HttpMethod.Post, InzageUrl, HttpStatusCode.Created, CreateInzage());

            var result = await PostAsync(bank, CreateInzage(), groepUitOdpc: s_groep);

            Assert.IsInstanceOfType<OkObjectResult>(result);
            Assert.AreEqual(1, bank.Requests.Count(r => r.Method == HttpMethod.Post));
        }

        [TestMethod]
        public async Task Aanmaken_weigert_als_eigenaargroep_uit_odpc_niet_van_gebruiker_is()
        {
            var bank = BankMetPublicatie(CreatePublicatie(zonderGroep: true));

            var result = await PostAsync(bank, CreateInzage(), groepUitOdpc: s_andereGroep);

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Aanmaken_weigert_als_publicatie_nergens_een_eigenaargroep_heeft()
        {
            var bank = BankMetPublicatie(CreatePublicatie(zonderGroep: true));

            var result = await PostAsync(bank, CreateInzage());

            Assert.IsInstanceOfType<BadRequestObjectResult>(result);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Aanmaken_geeft_502_als_publicatie_niet_opgehaald_kan_worden()
        {
            var bank = new StubPublicatiebankHandler().Respond(HttpMethod.Get, s_publicatieUrl, HttpStatusCode.InternalServerError);

            var result = await PostAsync(bank, CreateInzage());

            Assert.AreEqual(502, (result as StatusCodeResult)?.StatusCode);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Aanmaken_geeft_fout_door_als_publicatiebank_faalt()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Post, InzageUrl, HttpStatusCode.BadGateway);

            var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => PostAsync(bank, CreateInzage()));

            Assert.AreEqual(HttpStatusCode.BadGateway, ex.StatusCode);
        }

        [TestMethod]
        public async Task Aanmaken_weigert_begindatum_voor_publicatiedatum()
        {
            var bank = BankMetPublicatie();

            var result = await PostAsync(bank, CreateInzage(begin: new DateOnly(2026, 5, 31)));

            var error = result as UnprocessableEntityObjectResult;
            Assert.IsNotNull(error);
            Assert.IsTrue(((SerializableError)error.Value!).ContainsKey(nameof(InzageProcedure.DatumBeginInzagetermijn)));
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Aanmaken_staat_begindatum_toe_zonder_publicatiedatum()
        {
            var publicatie = CreatePublicatie();
            publicatie.GepubliceerdOp = null;
            var bank = BankMetPublicatie(publicatie).Respond(HttpMethod.Post, InzageUrl, HttpStatusCode.Created, CreateInzage());

            var result = await PostAsync(bank, CreateInzage(begin: new DateOnly(2020, 1, 1)));

            Assert.IsInstanceOfType<OkObjectResult>(result);
        }

        [TestMethod]
        [DataRow(BeschikbaarRechtsmiddel.Zienswijze, null, "2026-07-01", "2026-07-01", nameof(InzageProcedure.DatumEindeInzagetermijn), DisplayName = "einddatum gelijk aan begindatum")]
        [DataRow("beroep", null, null, null, nameof(InzageProcedure.BeschikbaarRechtsmiddel), DisplayName = "onbekend rechtsmiddel")]
        [DataRow(BeschikbaarRechtsmiddel.Ander, "http://reageer.example", null, null, nameof(InzageProcedure.UrlReactieformulier), DisplayName = "url zonder https")]
        [DataRow(BeschikbaarRechtsmiddel.Ander, "geen-url", null, null, nameof(InzageProcedure.UrlReactieformulier), DisplayName = "ongeldige url")]
        public async Task Aanmaken_weigert_ongeldige_invoer(string rechtsmiddel, string? url, string? begin, string? einde, string veld)
        {
            var bank = BankMetPublicatie();
            var inzage = CreateInzage(
                rechtsmiddel,
                url,
                begin == null ? null : DateOnly.Parse(begin),
                einde == null ? null : DateOnly.Parse(einde));

            var result = await PostAsync(bank, inzage);

            var error = result as UnprocessableEntityObjectResult;
            Assert.IsNotNull(error);
            Assert.IsTrue(((SerializableError)error.Value!).ContainsKey(veld));
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Aanmaken_weigert_url_reactieformulier_langer_dan_1000_tekens()
        {
            var bank = BankMetPublicatie();
            var url = "https://reageer.example/" + new string('a', 1000);

            var result = await PostAsync(bank, CreateInzage(BeschikbaarRechtsmiddel.Ander, url));

            Assert.IsInstanceOfType<UnprocessableEntityObjectResult>(result);
            AssertGeenWijziging(bank);
        }

        // Bijwerken

        [TestMethod]
        public async Task Bijwerken_gebruikt_publicatie_van_bestaande_inzageprocedure()
        {
            var bank = BankMetPublicatie()
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage())
                .Respond(HttpMethod.Put, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            var result = await PutAsync(bank, CreateInzage(publicatie: s_anderePublicatie));

            Assert.IsInstanceOfType<OkObjectResult>(result);
            Assert.AreEqual(s_publicatie, Sent(bank, HttpMethod.Put)?.Publicatie);
            Assert.IsFalse(bank.Requests.Any(r => r.PathAndQuery.Contains(s_anderePublicatie.ToString())));
        }

        [TestMethod]
        public async Task Bijwerken_vereist_geen_inzageprocedure_autorisatie_meer()
        {
            var bank = BankMetPublicatie()
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage())
                .Respond(HttpMethod.Put, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            var result = await PutAsync(bank, CreateInzage(), isGeautoriseerd: false);

            Assert.IsInstanceOfType<OkObjectResult>(result);
        }

        [TestMethod]
        public async Task Bijwerken_wijzigt_niets_als_gebruiker_niet_in_eigenaargroep_zit()
        {
            var bank = BankMetPublicatie(CreatePublicatie(s_andereGroep))
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            var result = await PutAsync(bank, CreateInzage());

            Assert.IsInstanceOfType<NotFoundResult>(result);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Bijwerken_geeft_502_als_inzageprocedure_niet_opgehaald_kan_worden()
        {
            var bank = new StubPublicatiebankHandler().Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.InternalServerError);

            var result = await PutAsync(bank, CreateInzage());

            Assert.AreEqual(502, (result as StatusCodeResult)?.StatusCode);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        [DataRow(BeschikbaarRechtsmiddel.Zienswijze, "https://genegeerd.example", null, DisplayName = "zienswijze: url wordt afgeleid")]
        [DataRow(BeschikbaarRechtsmiddel.Bezwaar, "https://genegeerd.example", null, DisplayName = "bezwaar: url wordt afgeleid")]
        [DataRow(BeschikbaarRechtsmiddel.Ander, null, "", DisplayName = "ander zonder url: lege string")]
        [DataRow(BeschikbaarRechtsmiddel.Ander, "https://reageer.example/formulier", "https://reageer.example/formulier", DisplayName = "ander met url: url blijft behouden")]
        public async Task Bijwerken_bepaalt_url_reactieformulier_op_basis_van_rechtsmiddel(string rechtsmiddel, string? url, string? verwacht)
        {
            var bank = BankMetPublicatie()
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage())
                .Respond(HttpMethod.Put, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            await PutAsync(bank, CreateInzage(rechtsmiddel, url));

            Assert.AreEqual(verwacht, Sent(bank, HttpMethod.Put)?.UrlReactieformulier);
            if (verwacht == null)
            {
                Assert.IsFalse(SentRaw(bank, HttpMethod.Put)!.Contains("urlReactieformulier"));
            }
        }

        [TestMethod]
        [DataRow("2026-05-31", "2026-07-01", nameof(InzageProcedure.DatumBeginInzagetermijn), DisplayName = "begindatum voor publicatiedatum")]
        [DataRow("2026-07-01", "2026-07-01", nameof(InzageProcedure.DatumEindeInzagetermijn), DisplayName = "einddatum niet na begindatum")]
        public async Task Bijwerken_weigert_ongeldige_inzagetermijn(string begin, string einde, string veld)
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            var result = await PutAsync(bank, CreateInzage(begin: DateOnly.Parse(begin), einde: DateOnly.Parse(einde)));

            var error = result as UnprocessableEntityObjectResult;
            Assert.IsNotNull(error);
            Assert.IsTrue(((SerializableError)error.Value!).ContainsKey(veld));
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Bijwerken_valideert_invoer()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            var result = await PutAsync(bank, CreateInzage(BeschikbaarRechtsmiddel.Ander, "http://reageer.example"));

            Assert.IsInstanceOfType<UnprocessableEntityObjectResult>(result);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Bijwerken_geeft_fout_door_als_publicatiebank_faalt()
        {
            var bank = BankMetPublicatie()
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage())
                .Respond(HttpMethod.Put, s_inzageUrl, HttpStatusCode.BadGateway);

            var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => PutAsync(bank, CreateInzage()));

            Assert.AreEqual(HttpStatusCode.BadGateway, ex.StatusCode);
        }

        // Verwijderen

        private static Task<IActionResult> DeleteAsync(StubPublicatiebankHandler bank) =>
            new InzageProcedureVerwijderenController(bank.ClientFactory, Groepen()).Delete(s_inzage, default);

        [TestMethod]
        public async Task Verwijderen_verwijdert_inzageprocedure_bij_publicatiebank()
        {
            var bank = BankMetPublicatie()
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage())
                .Respond(HttpMethod.Delete, s_inzageUrl, HttpStatusCode.NoContent);

            var result = await DeleteAsync(bank);

            Assert.AreEqual(204, (result as StatusCodeResult)?.StatusCode);
            Assert.AreEqual(1, bank.Requests.Count(r => r.Method == HttpMethod.Delete));
        }

        [TestMethod]
        public async Task Verwijderen_verwijdert_niets_als_gebruiker_niet_in_eigenaargroep_zit()
        {
            var bank = BankMetPublicatie(CreatePublicatie(s_andereGroep))
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage());

            var result = await DeleteAsync(bank);

            Assert.IsInstanceOfType<NotFoundResult>(result);
            AssertGeenWijziging(bank);
        }

        [TestMethod]
        public async Task Verwijderen_geeft_502_als_publicatiebank_faalt()
        {
            var bank = BankMetPublicatie()
                .Respond(HttpMethod.Get, s_inzageUrl, HttpStatusCode.OK, CreateInzage())
                .Respond(HttpMethod.Delete, s_inzageUrl, HttpStatusCode.InternalServerError);

            var result = await DeleteAsync(bank);

            Assert.AreEqual(502, (result as StatusCodeResult)?.StatusCode);
        }

        // Raadplegen

        private static async Task<PagedResponseModel<InzageProcedure>?> GetAsync(StubPublicatiebankHandler bank, bool isGebruiker)
        {
            var result = await new InzageProcedureOverzichtController(bank.ClientFactory, new StubGebruikersgroepService([], isGebruiker))
                .Get(s_publicatie, s_user, default);

            return (result as OkObjectResult)?.Value as PagedResponseModel<InzageProcedure>;
        }

        private static PagedResponseModel<InzageProcedure> Page() => new() { Results = [CreateInzage()], Count = 1 };

        [TestMethod]
        public async Task Raadplegen_gebruikt_eigenaargroep_uit_odpc_als_publicatie_geen_groep_heeft()
        {
            var bank = BankMetPublicatie(CreatePublicatie(zonderGroep: true)).Respond(HttpMethod.Get, InzageUrl, HttpStatusCode.OK, Page());
            var groepen = new StubGebruikersgroepService([], gebruikersgroepen: [s_groep],
                eigenaarGroepUitOdpc: new EigenaarGroep { identifier = s_groep.ToString(), weergaveNaam = "Groep" });

            var result = await new InzageProcedureOverzichtController(bank.ClientFactory, groepen).Get(s_publicatie, s_user, default);

            Assert.AreEqual(1, ((result as OkObjectResult)?.Value as PagedResponseModel<InzageProcedure>)?.Count);
        }

        [TestMethod]
        public async Task Raadplegen_geeft_niets_als_eigenaargroep_uit_odpc_niet_van_gebruiker_is()
        {
            var bank = BankMetPublicatie(CreatePublicatie(zonderGroep: true)).Respond(HttpMethod.Get, InzageUrl, HttpStatusCode.OK, Page());
            var groepen = new StubGebruikersgroepService([], gebruikersgroepen: [s_groep],
                eigenaarGroepUitOdpc: new EigenaarGroep { identifier = s_andereGroep.ToString(), weergaveNaam = "Groep" });

            var result = await new InzageProcedureOverzichtController(bank.ClientFactory, groepen).Get(s_publicatie, s_user, default);

            Assert.AreEqual(0, ((result as OkObjectResult)?.Value as PagedResponseModel<InzageProcedure>)?.Count);
            Assert.IsFalse(bank.Requests.Any(r => r.PathAndQuery.StartsWith(InzageUrl)));
        }

        [TestMethod]
        public async Task Raadplegen_geeft_inzageprocedure_aan_groepsgebruiker()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Get, InzageUrl, HttpStatusCode.OK, Page());

            var page = await GetAsync(bank, isGebruiker: true);

            Assert.AreEqual(1, page?.Count);
            Assert.AreEqual(s_inzage, page?.Results.Single().Uuid);
            StringAssert.Contains(bank.Requests.Last().PathAndQuery, $"publicatie={s_publicatie}");
        }

        [TestMethod]
        public async Task Raadplegen_geeft_inzageprocedure_aan_eigenaar_buiten_groep()
        {
            var bank = BankMetPublicatie(CreatePublicatie(eigenaar: UserId)).Respond(HttpMethod.Get, InzageUrl, HttpStatusCode.OK, Page());

            var page = await GetAsync(bank, isGebruiker: false);

            Assert.AreEqual(1, page?.Count);
        }

        [TestMethod]
        public async Task Raadplegen_geeft_niets_aan_gebruiker_zonder_toegang_tot_publicatie()
        {
            var bank = BankMetPublicatie(CreatePublicatie(eigenaar: "iemand-anders")).Respond(HttpMethod.Get, InzageUrl, HttpStatusCode.OK, Page());

            var page = await GetAsync(bank, isGebruiker: false);

            Assert.AreEqual(0, page?.Count);
            Assert.IsFalse(bank.Requests.Any(r => r.PathAndQuery.StartsWith(InzageUrl)));
        }

        [TestMethod]
        public async Task Raadplegen_geeft_502_als_publicatiebank_faalt()
        {
            var bank = BankMetPublicatie().Respond(HttpMethod.Get, InzageUrl, HttpStatusCode.InternalServerError);

            var result = await new InzageProcedureOverzichtController(bank.ClientFactory, Groepen())
                .Get(s_publicatie, s_user, default);

            Assert.AreEqual(502, (result as StatusCodeResult)?.StatusCode);
        }
    }
}
