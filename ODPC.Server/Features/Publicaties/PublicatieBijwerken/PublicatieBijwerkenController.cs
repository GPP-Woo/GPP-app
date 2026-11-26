using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ODPC.Apis.Odrc;
using ODPC.Authentication;
using ODPC.Data;

namespace ODPC.Features.Publicaties.PublicatieBijwerken
{
    [ApiController]
    public class PublicatieBijwerkenController(
        OdpcDbContext context,
        IOdrcClientFactory clientFactory,
        IGebruikersgroepService gebruikersgroepService,
        OdpcUser user) : ControllerBase
    {
        [HttpPut("api/v2/publicaties/{uuid:guid}")]
        public async Task<IActionResult> Put(Guid uuid, Publicatie publicatie, CancellationToken token)
        {
            Guid? eigenaarGroepIdentifier = Guid.TryParse(publicatie.EigenaarGroep?.identifier, out var identifier)
                ? identifier
                : null;

            var gebruikersgroepWaardelijstUuids = await gebruikersgroepService.GetWaardelijstUuidsAsync(eigenaarGroepIdentifier, token);

            if (publicatie.EigenaarGroep == null)
            {
                ModelState.AddModelError(nameof(publicatie.EigenaarGroep), "Publicatie is niet gekoppeld aan een gebruikergroep");
                return BadRequest(ModelState);
            }

            if (eigenaarGroepIdentifier == null || !await gebruikersgroepService.IsGebruikersgroepGebruikerAsync(eigenaarGroepIdentifier.Value, token))
            {
                ModelState.AddModelError(nameof(publicatie.EigenaarGroep), "Gebruiker is niet geautoriseerd voor deze gebruikersgroep");
                return BadRequest(ModelState);
            }

            if (!string.IsNullOrEmpty(publicatie.Publisher) && !gebruikersgroepWaardelijstUuids.Contains(publicatie.Publisher))
            {
                ModelState.AddModelError(nameof(publicatie.Publisher), "Gebruiker is niet geautoriseerd voor deze organisatie");
                return BadRequest(ModelState);
            }

            if (publicatie.InformatieCategorieen != null && publicatie.InformatieCategorieen.Any(c => !gebruikersgroepWaardelijstUuids.Contains(c)))
            {
                ModelState.AddModelError(nameof(publicatie.InformatieCategorieen), "Gebruiker is niet geautoriseerd voor deze informatiecategorieën");
                return BadRequest(ModelState);
            }

            if (publicatie.Onderwerpen != null && publicatie.Onderwerpen.Any(c => !gebruikersgroepWaardelijstUuids.Contains(c)))
            {
                ModelState.AddModelError(nameof(publicatie.Onderwerpen), "Gebruiker is niet geautoriseerd voor deze onderwerpen");
                return BadRequest(ModelState);
            }

            // PUBLICATIEBANK

            using var client = clientFactory.Create("Publicatie bijwerken");

            var url = $"/api/v2/publicaties/{uuid}";

            // publicatie ophalen
            using var getResponse = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);

            if (!getResponse.IsSuccessStatusCode)
            {
                return StatusCode(502);
            }

            var json = await getResponse.Content.ReadFromJsonAsync<Publicatie>(token);

            if (json == null)
            {
                return NotFound();
            }

            json.EigenaarGroep ??= await gebruikersgroepService.TryAndGetEigenaarGroepFromOdpcAsync(uuid, token);

            // gebruiker mag publicatie bijwerken/claimen als in groep van publicatie zit
            var isGebruikersgroepGebruiker = Guid.TryParse(json.EigenaarGroep?.identifier, out var jsonIdentifier)
                && await gebruikersgroepService.IsGebruikersgroepGebruikerAsync(jsonIdentifier, token);

            if (!isGebruikersgroepGebruiker)
            {
                return NotFound();
            }

            publicatie.Eigenaar = new Eigenaar { identifier = user.Id, weergaveNaam = user.FullName };

            // publicatie bijwerken
            using var putResponse = await client.PutAsJsonAsync<Publicatie>(url, publicatie, token);

            putResponse.EnsureSuccessStatusCode();

            var viewModel = await putResponse.Content.ReadFromJsonAsync<Publicatie>(token);

            if (viewModel == null)
            {
                return NotFound();
            }

            // ODPC

            // As we're now registering the publicatie <> EigenaarGroep relation in the PUBLICATIEBANK
            // at each update of an existing publicatie the Gebruikersgroep <> Publicatie relationship will be removed from ODPC
            await context.GebruikersgroepPublicatie
                .Where(x => x.PublicatieUuid == uuid)
                .ExecuteDeleteAsync(token);

            await context.SaveChangesAsync(token);

            return Ok(viewModel);
        }
    }
}
