using AppAjuntament.Models;
using AppAjuntament.Models.Cursets;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Services;

public class TercersRelacionsService : ITercersRelacionsService
{
    private readonly GestorSubvencionsContext _context;

    public TercersRelacionsService(GestorSubvencionsContext context) => _context = context;

    public IQueryable<int> TercersAmb(RelacioTercer relacio) => relacio switch
    {
        RelacioTercer.Voluntari => _context.Voluntaris
            .Where(v => v.TercerId != null)
            .Select(v => v.TercerId!.Value),

        RelacioTercer.Alumne => _context.AlumnesCursets
            .Where(i => i.Alumne!.Actiu
                        && i.Curset!.Actiu
                        && (i.Estat == EstatInscripcio.Sollicitada
                            || i.Estat == EstatInscripcio.Admesa
                            || i.Estat == EstatInscripcio.LlistaEspera))
            .Select(i => i.Alumne!.TercerId),

        RelacioTercer.Armes => _context.Armes
            .Where(a => a.TercerId != null && a.DataBaixa == null)
            .Select(a => a.TercerId!.Value)
            .Union(_context.ArmesLlicencies.Select(l => l.TercerId)),

        _ => throw new ArgumentOutOfRangeException(nameof(relacio), relacio, "Cal una sola relació.")
    };

    public async Task<Dictionary<int, RelacioTercer>> ObtenirAsync(
        IReadOnlyCollection<int> tercerIds, CancellationToken ct = default)
    {
        var resultat = new Dictionary<int, RelacioTercer>();
        if (tercerIds.Count == 0) return resultat;

        foreach (var relacio in new[] { RelacioTercer.Voluntari, RelacioTercer.Alumne, RelacioTercer.Armes })
        {
            var ids = await TercersAmb(relacio)
                .Where(id => tercerIds.Contains(id))
                .Distinct()
                .ToListAsync(ct);

            foreach (var id in ids)
                resultat[id] = resultat.GetValueOrDefault(id) | relacio;
        }

        return resultat;
    }
}
