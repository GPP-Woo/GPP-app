using Microsoft.AspNetCore.Mvc;
using ODPC.Apis.Odrc;
using ODPC.Authentication;

namespace ODPC.Features.Documenten.UploadBestandsdeel
{
    public class UploadBestandsdeelEndpoint
    {
        public static void Map(IEndpointRouteBuilder builder) => builder.MapPut(
            "api/{version:regex(^v[0-9]+\\z)}/documenten/{docUuid:guid}/bestandsdelen/{partUuid:guid}",
            async (string version, Guid docUuid, Guid partUuid, HttpRequest request, IOdrcClientFactory clientFactory, OdpcUser user, IConfiguration config, CancellationToken token) =>
            {
                // document ophalen
                using var documentClient = clientFactory.Create("Document ophalen");

                using var documentResponse =
                    await documentClient.GetAsync($"/api/v2/documenten/{docUuid}", HttpCompletionOption.ResponseHeadersRead, token);

                if (!documentResponse.IsSuccessStatusCode)
                {
                    return Results.StatusCode(502);
                }

                var documentJson = await documentResponse.Content.ReadFromJsonAsync<PublicatieDocument>(token);

                if (!string.Equals(documentJson?.Eigenaar?.identifier, user.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return Results.NotFound();
                }

                // bestandsdeel uploaden
                using var client = clientFactory.Create("Upload bestandsdeel");
                var timeoutInMinutes = int.TryParse(config["UPLOAD_TIMEOUT_MINUTES"], out var m)
                    ? m
                    : 10;
                client.Timeout = TimeSpan.FromMinutes(timeoutInMinutes);

                using var content = new StreamContent(request.Body);
                content.Headers.Add("Content-Type", request.Headers.ContentType.AsEnumerable());
                content.Headers.ContentLength = request.Headers.ContentLength;

                using var requestMessage = new HttpRequestMessage(HttpMethod.Put, $"/api/{version}/documenten/{docUuid}/bestandsdelen/{partUuid}");
                requestMessage.Content = content;
                using var response = await client.SendAsync(requestMessage, HttpCompletionOption.ResponseHeadersRead, token);

                response.EnsureSuccessStatusCode();
                return Results.NoContent();
            })
        .WithMetadata(new DisableRequestSizeLimitAttribute());
    }
}