using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Features.Publicaties;

namespace ODPC.Features.InzageProcedures.InzageProcedureAanmaken
{
    [ApiController]
    public class InzageProcedureAanmakenController(
        IOdrcClientFactory clientFactory,
        IGebruikersgroepService gebruikersgroepService) : ControllerBase
    {
        [HttpPost("api/v3/inzageprocedure")]
        public async Task<IActionResult> Post(InzageProcedure inzageProcedure, CancellationToken token)
        {
            using var client = clientFactory.Create("Inzageprocedure aanmaken");

            // publicatie ophalen om de eigenaar-groep van de publicatie te bepalen
            using var publicatieResponse = await client.GetAsync(
                $"/api/v3/publicaties/{inzageProcedure.Publicatie}", HttpCompletionOption.ResponseHeadersRead, token);

            if (!publicatieResponse.IsSuccessStatusCode)
            {
                return StatusCode(502);
            }

            var publicatie = await publicatieResponse.Content.ReadFromJsonAsync<Publicatie>(token);

            if (publicatie != null)
            {
                publicatie.EigenaarGroep ??= await gebruikersgroepService.TryAndGetEigenaarGroepFromOdpcAsync(inzageProcedure.Publicatie, token);
            }

            Guid? eigenaarGroepIdentifier = Guid.TryParse(publicatie?.EigenaarGroep?.identifier, out var identifier)
                ? identifier
                : null;

            // autorisatie via gebruikergroep voor inzage-procedure geldt alleen bij het (voor het eerst) koppelen
            if (!await gebruikersgroepService.IsGeautoriseerdVoorInzageProcedureAsync(eigenaarGroepIdentifier, token))
            {
                ModelState.AddModelError(nameof(InzageProcedure), "Gebruiker is niet geautoriseerd voor het koppelen van een Inzage-procedure");
                return BadRequest(ModelState);
            }

            if (!InzageProcedureDatumValidator.IsValid(inzageProcedure, publicatie, ModelState))
            {
                return UnprocessableEntity(ModelState);
            }

            if (!InzageProcedureRechtsmiddelValidator.IsValid(inzageProcedure, ModelState))
            {
                return UnprocessableEntity(ModelState);
            }

            // urlReactieformulier is alleen door de gebruiker in te vullen bij "ander"
            if (inzageProcedure.BeschikbaarRechtsmiddel != BeschikbaarRechtsmiddel.Ander)
            {
                inzageProcedure.UrlReactieformulier = null;
            }
            else
            {
                // lege string zodat de publicatiebank de url niet zelf afleidt
                inzageProcedure.UrlReactieformulier ??= "";
            }

            // inzage-procedure registreren/koppelen

            var url = "/api/v3/inzageprocedure";

            using var response = await client.PostAsJsonAsync(url, inzageProcedure, token);

            response.EnsureSuccessStatusCode();

            var viewModel = await response.Content.ReadFromJsonAsync<InzageProcedure>(token);

            return viewModel == null ? NotFound() : Ok(viewModel);
        }
    }
}
