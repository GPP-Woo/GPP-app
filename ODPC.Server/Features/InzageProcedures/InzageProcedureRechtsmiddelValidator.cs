using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ODPC.Features.InzageProcedures
{
    public static class InzageProcedureRechtsmiddelValidator
    {
        public static bool IsValid(InzageProcedure inzageProcedure, ModelStateDictionary modelState)
        {
            // alleen inkomende verzoeken worden gevalideerd; de publicatiebank kan later waarden toevoegen
            if (inzageProcedure.BeschikbaarRechtsmiddel is not (
                BeschikbaarRechtsmiddel.Zienswijze or BeschikbaarRechtsmiddel.Bezwaar or BeschikbaarRechtsmiddel.Ander))
            {
                modelState.AddModelError(
                    nameof(InzageProcedure.BeschikbaarRechtsmiddel),
                    "Beschikbaar rechtsmiddel moet zienswijze, bezwaar of ander zijn");

                return false;
            }

            // bij andere rechtsmiddelen wordt urlReactieformulier genegeerd en afgeleid
            if (inzageProcedure.BeschikbaarRechtsmiddel != BeschikbaarRechtsmiddel.Ander
                || string.IsNullOrEmpty(inzageProcedure.UrlReactieformulier))
            {
                return true;
            }

            if (inzageProcedure.UrlReactieformulier.Length > 1000)
            {
                modelState.AddModelError(
                    nameof(InzageProcedure.UrlReactieformulier),
                    "URL reactieformulier mag maximaal 1000 tekens bevatten");

                return false;
            }

            if (!Uri.TryCreate(inzageProcedure.UrlReactieformulier, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps)
            {
                modelState.AddModelError(
                    nameof(InzageProcedure.UrlReactieformulier),
                    "URL reactieformulier moet een geldige https-URL zijn");

                return false;
            }

            return true;
        }
    }
}
