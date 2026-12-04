using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Features.Publicaties;

namespace ODPC.Features.InzageProcedures.InzageProcedureBijwerken
{
    [ApiController]
    public class InzageProcedureBijwerkenController(
        IOdrcClientFactory clientFactory,
        IGebruikersgroepService gebruikersgroepService) : ControllerBase
    {
        [HttpPut("api/v3/inzageprocedure/{uuid:guid}")]
        public async Task<IActionResult> Put(Guid uuid, InzageProcedure inzageProcedure, CancellationToken token)
        {
            using var client = clientFactory.Create("Inzageprocedure bijwerken");

            var url = $"/api/v3/inzageprocedure/{uuid}";

            // bestaande inzageprocedure ophalen: de daaraan gekoppelde publicatie is leidend voor de autorisatiecheck,
            // niet het publicatieveld in de binnenkomende request, dat mogelijk gemanipuleerd is
            using var getResponse = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);

            if (!getResponse.IsSuccessStatusCode)
            {
                return StatusCode(502);
            }

            var bestaandeInzageProcedure = await getResponse.Content.ReadFromJsonAsync<InzageProcedure>(token);

            if (bestaandeInzageProcedure == null)
            {
                return NotFound();
            }

            // publicatie ophalen

            using var publicatieResponse = await client.GetAsync(
                $"/api/v3/publicaties/{bestaandeInzageProcedure.Publicatie}", HttpCompletionOption.ResponseHeadersRead, token);

            if (!publicatieResponse.IsSuccessStatusCode)
            {
                return StatusCode(502);
            }

            var publicatie = await publicatieResponse.Content.ReadFromJsonAsync<Publicatie>(token);

            // eenmaal gekoppeld aan een publicatie is de inzage-procedure-autorisatie niet meer leidend bij bijwerken
            // de gebruiker moet wel lid zijn van de eigenaar-groep van de publicatie
            var isGebruikersgroepGebruiker = Guid.TryParse(publicatie?.EigenaarGroep?.identifier, out var eigenaarGroepIdentifier)
                && await gebruikersgroepService.IsGebruikersgroepGebruikerAsync(eigenaarGroepIdentifier, token);

            if (!isGebruikersgroepGebruiker)
            {
                return NotFound();
            }

            if (!InzageProcedureDatumValidator.IsValid(inzageProcedure, publicatie, ModelState))
            {
                return UnprocessableEntity(ModelState);
            }

            if (!InzageProcedureRechtsmiddelValidator.IsValid(inzageProcedure, ModelState))
            {
                return UnprocessableEntity(ModelState);
            }

            inzageProcedure.Publicatie = bestaandeInzageProcedure.Publicatie;

            // urlReactieformulier wordt afgeleid, behalve bij "ander" (door gebruiker ingevuld)
            if (inzageProcedure.BeschikbaarRechtsmiddel != BeschikbaarRechtsmiddel.Ander)
            {
                inzageProcedure.UrlReactieformulier = null;
            }
            else
            {
                // lege string zodat de publicatiebank de url niet zelf afleidt
                inzageProcedure.UrlReactieformulier ??= "";
            }

            // inzage-procedure bijwerken

            using var putResponse = await client.PutAsJsonAsync(url, inzageProcedure, token);

            putResponse.EnsureSuccessStatusCode();

            var viewModel = await putResponse.Content.ReadFromJsonAsync<InzageProcedure>(token);

            return viewModel == null ? NotFound() : Ok(viewModel);
        }
    }
}
