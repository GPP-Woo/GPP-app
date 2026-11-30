using ODPC.Features;
using ODPC.Features.Publicaties;

namespace ODPC.Test.Infrastructure
{
    public class StubGebruikersgroepService(
        IReadOnlyList<string> waardelijstUuids,
        bool isGebruiker = true,
        IReadOnlyCollection<Guid>? gebruikersgroepen = null) : IGebruikersgroepService
    {
        public Task<IReadOnlyList<string>> GetWaardelijstUuidsAsync(Guid? gebruikersgroepUuid, CancellationToken token) =>
            Task.FromResult(waardelijstUuids);

        public Task<bool> IsGebruikersgroepGebruikerAsync(Guid gebruikersgroepUuid, CancellationToken token) =>
            Task.FromResult(gebruikersgroepen?.Contains(gebruikersgroepUuid) ?? isGebruiker);

        public Task<EigenaarGroep?> TryAndGetEigenaarGroepFromOdpcAsync(Guid publicatieUuid, CancellationToken token) =>
            Task.FromResult<EigenaarGroep?>(null);

        public Task<bool> IsGeautoriseerdVoorInzageProcedureAsync(Guid? gebruikersgroepUuid, CancellationToken token) =>
            Task.FromResult(true);
    }
}
