using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Authentication;

namespace ODPC.Features.Publicaties.PublicatieRegistreren
{
    [ApiController]
    public class PublicatieRegistrerenController(
        IOdrcClientFactory clientFactory,
        IGebruikersgroepService gebruikersgroepService,
        OdpcUser user) : ControllerBase
    {
        [HttpPost("api/v2/publicaties")]
        public async Task<IActionResult> Post(Publicatie publicatie, CancellationToken token)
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

            using var client = clientFactory.Create("Publicatie registreren");

            var url = "/api/v2/publicaties";

            publicatie.Eigenaar = new Eigenaar { identifier = user.Id, weergaveNaam = user.FullName };

            using var response = await client.PostAsJsonAsync<Publicatie>(url, publicatie, token);

            response.EnsureSuccessStatusCode();

            var viewModel = await response.Content.ReadFromJsonAsync<Publicatie>(token);

            return viewModel == null ? NotFound() : Ok(viewModel);
        }
    }
}
