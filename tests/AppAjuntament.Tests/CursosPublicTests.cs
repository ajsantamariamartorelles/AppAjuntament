using AppAjuntament.Models.Cursets.Dto;
using AppAjuntament.Pages.Cursets;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>Missatge de la pàgina pública de cursos quan la inscripció encara no s'ha obert.</summary>
public class CursosPublicTests
{
    [Fact]
    public void Diu_quan_s_obrira_la_inscripcio_si_es_coneix_la_data()
    {
        var curs = new CursetPublicDto { InscripcioInici = new DateTime(2026, 11, 15) };

        Assert.Equal("La inscripció s'obrirà el 15/11/2026.", CursosPublic.MissatgeProperament(curs));
    }

    [Fact]
    public void Sense_data_d_inici_manté_el_missatge_generic()
    {
        var curs = new CursetPublicDto { InscripcioInici = null };

        Assert.Equal("La inscripció encara no s'ha obert.", CursosPublic.MissatgeProperament(curs));
    }
}
