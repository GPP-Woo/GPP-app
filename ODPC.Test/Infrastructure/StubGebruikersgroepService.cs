using ODPC.Features;
using ODPC.Features.Publicaties;

namespace ODPC.Test.Infrastructure
{
    public class StubGebruikersgroepService(
        IReadOnlyList<string> waardelijstUuids,
        bool isGebruiker = true,
        IReadOnlyCollection<Guid>? gebruikersgroepen = null,
        bool isGeautoriseerdVoorInzageProcedure = true,
        EigenaarGroep? eigenaarGroepUitOdpc = null) : IGebruikersgroepService
    {
        public Task<IReadOnlyList<string>> GetWaardelijstUuidsAsync(Guid? gebruikersgroepUuid, CancellationToken token) =>
            Task.FromResult(waardelijstUuids);

        public Task<bool> IsGebruikersgroepGebruikerAsync(Guid gebruikersgroepUuid, CancellationToken token) =>
            Task.FromResult(gebruikersgroepen?.Contains(gebruikersgroepUuid) ?? isGebruiker);

        public Task<EigenaarGroep?> TryAndGetEigenaarGroepFromOdpcAsync(Guid publicatieUuid, CancellationToken token) =>
            Task.FromResult(eigenaarGroepUitOdpc);

        // net als de echte service: alleen geautoriseerd als de gebruiker lid is van de (geautoriseerde) groep
        public Task<bool> IsGeautoriseerdVoorInzageProcedureAsync(Guid? gebruikersgroepUuid, CancellationToken token) =>
            Task.FromResult(isGeautoriseerdVoorInzageProcedure
                && gebruikersgroepUuid is Guid groep
                && (gebruikersgroepen?.Contains(groep) ?? isGebruiker));
    }
}
