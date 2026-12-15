using AppAjuntament.Services.Cursets;

namespace AppAjuntament.Jobs;

/// <summary>
/// Cada dia passa a "Baixa" les inscripcions de cursets que tenien una baixa programada
/// (admeses amb data de baixa ja passada). Fins aquell dia la persona conserva la plaça i
/// continua a les llistes d'assistència.
/// </summary>
public class BaixesProgramadesJob
{
    private readonly ICursetsCatalogService _catalog;
    private readonly ILogger<BaixesProgramadesJob> _logger;

    public BaixesProgramadesJob(ICursetsCatalogService catalog, ILogger<BaixesProgramadesJob> logger)
    {
        _catalog = catalog;
        _logger = logger;
    }

    public async Task AplicarAsync()
    {
        var n = await _catalog.AplicarBaixesProgramadesAsync();
        if (n > 0)
            _logger.LogInformation("Baixes programades de cursets aplicades: {N}.", n);
    }
}
