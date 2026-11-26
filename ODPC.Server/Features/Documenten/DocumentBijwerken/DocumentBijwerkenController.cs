using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Authentication;

namespace ODPC.Features.Documenten.DocumentBijwerken
{
    [ApiController]
    public class DocumentBijwerkenController(IOdrcClientFactory clientFactory, OdpcUser user) : ControllerBase
    {
        [HttpPut("api/v2/documenten/{uuid:guid}")]
        public async Task<IActionResult> Put(Guid uuid, PublicatieDocumentUpsert document, CancellationToken token)
        {
            using var client = clientFactory.Create("Document bijwerken");

            var url = $"/api/v2/documenten/{uuid}";

            // document ophalen
            using var getResponse = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);

            if (!getResponse.IsSuccessStatusCode)
            {
                return StatusCode(502);
            }

            var json = await getResponse.Content.ReadFromJsonAsync<PublicatieDocument>(token);

            if (json == null || !string.Equals(json.Eigenaar?.identifier, user.Id, StringComparison.OrdinalIgnoreCase))
            {
                return NotFound();
            }

            // document bijwerken
            using var putResponse = await client.PutAsJsonAsync(url, document, token);

            putResponse.EnsureSuccessStatusCode();

            var viewModel = await putResponse.Content.ReadFromJsonAsync<PublicatieDocument>(token);

            return Ok(viewModel);
        }
    }
}
