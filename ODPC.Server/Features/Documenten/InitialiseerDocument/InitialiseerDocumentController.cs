using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Authentication;
using ODPC.Features.Publicaties;

namespace ODPC.Features.Documenten.InitialiseerDocument
{
    [ApiController]
    public class InitialiseerDocumentController(IOdrcClientFactory clientFactory, OdpcUser user) : ControllerBase
    {
        [HttpPost("api/{version}/documenten")]
        public async Task<IActionResult> Post(string version, PublicatieDocumentUpsert document, CancellationToken token)
        {
            using var client = clientFactory.Create("Initialiseer document");

            // publicatie ophalen
            using var publicatieResponse =
                await client.GetAsync($"/api/{version}/publicaties/{document.Publicatie}", HttpCompletionOption.ResponseHeadersRead, token);

            if (!publicatieResponse.IsSuccessStatusCode)
            {
                return StatusCode(502);
            }

            var publicatieJson = await publicatieResponse.Content.ReadFromJsonAsync<Publicatie>(token);

            if (!string.Equals(publicatieJson?.Eigenaar?.identifier, user.Id, StringComparison.OrdinalIgnoreCase))
            {
                return NotFound();
            }

            // document initialiseren
            var url = $"/api/{version}/documenten";

            using var response = await client.PostAsJsonAsync(url, document, token);

            response.EnsureSuccessStatusCode();

            var viewModel = await response.Content.ReadFromJsonAsync<PublicatieDocument>(token);

            return Ok(viewModel);
        }
    }
}